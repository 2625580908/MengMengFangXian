using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using AOT;
using UnityEngine;
using UnityEngine.XR.OpenXR.Features;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.XR.OpenXR.Features;
#endif

#if UNITY_EDITOR
[OpenXRFeature(UiName = "Stable extension-name lifetime", Company = "CuteDefense", Version = "1.0.0",
    Desc = "Retains xrCreateInstance extension names until instance destruction for the installed PICO native bridge.",
    FeatureId = "com.cutedefense.openxr.extension-lifetime", Priority = 1000,
    BuildTargetGroups = new[] { BuildTargetGroup.Android })]
#endif
public sealed class OpenXRExtensionLifetime : OpenXRFeature
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate int GetProc(ulong instance, IntPtr name, out IntPtr function);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate int CreateInstance(IntPtr info, out ulong instance);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate int DestroyInstance(ulong instance);

    [StructLayout(LayoutKind.Sequential)]
    public struct ApplicationInfo
    {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 128)] public byte[] applicationName;
        public uint applicationVersion;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 128)] public byte[] engineName;
        public uint engineVersion;
        public ulong apiVersion;
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct InstanceCreateInfo
    {
        public int type;
        public IntPtr next;
        public ulong createFlags;
        public ApplicationInfo applicationInfo;
        public uint enabledApiLayerCount;
        public IntPtr enabledApiLayerNames;
        public uint enabledExtensionCount;
        public IntPtr enabledExtensionNames;
    }

    public static readonly int InfoSize = Marshal.SizeOf<InstanceCreateInfo>();
    public static readonly int CountOffset = (int)Marshal.OffsetOf<InstanceCreateInfo>(nameof(InstanceCreateInfo.enabledExtensionCount));
    public static readonly int NamesOffset = (int)Marshal.OffsetOf<InstanceCreateInfo>(nameof(InstanceCreateInfo.enabledExtensionNames));
    static readonly GetProc resolveCallback = Resolve;
    static readonly CreateInstance createCallback = Create;
    static readonly DestroyInstance destroyCallback = Destroy;
    static readonly object sync = new object();
    static readonly Dictionary<ulong, Names> retained = new Dictionary<ulong, Names>();
    static GetProc nextGetProc;
    static CreateInstance nextCreate;
    static DestroyInstance nextDestroy;
    static int allocations, extensions;
    public static int NativeAllocationCount => allocations;
    public static int CopiedExtensionCount => extensions;
    public static bool HasRetainedNames => extensions > 0;
    public static int RetainedInstanceCount { get { lock (sync) return retained.Count; } }

    protected override IntPtr HookGetInstanceProcAddr(IntPtr function) => WrapGetProc(function);
    public static IntPtr WrapGetProc(IntPtr function)
    {
        if (IntPtr.Size != 8 || InfoSize != 328 || CountOffset != 312 || NamesOffset != 320)
            throw new PlatformNotSupportedException("OpenXR instance ABI does not match the verified 64-bit layout.");
        if (function == IntPtr.Zero || function == Marshal.GetFunctionPointerForDelegate(resolveCallback))
            throw new ArgumentException("A downstream OpenXR function resolver is required.");
        nextGetProc = Marshal.GetDelegateForFunctionPointer<GetProc>(function);
        return Marshal.GetFunctionPointerForDelegate(resolveCallback);
    }
    [MonoPInvokeCallback(typeof(GetProc))]
    static int Resolve(ulong instance, IntPtr name, out IntPtr function)
    {
        function = IntPtr.Zero;
        try
        {
            int result = nextGetProc(instance, name, out function);
            if (result < 0 || function == IntPtr.Zero) return result;
            string command = Marshal.PtrToStringAnsi(name);
            if (command == "xrCreateInstance")
            {
                var callback = Marshal.GetFunctionPointerForDelegate(createCallback);
                if (function == callback) return -2;
                nextCreate = Marshal.GetDelegateForFunctionPointer<CreateInstance>(function); function = callback;
            }
            else if (command == "xrDestroyInstance")
            {
                var callback = Marshal.GetFunctionPointerForDelegate(destroyCallback);
                if (function == callback) return -2;
                nextDestroy = Marshal.GetDelegateForFunctionPointer<DestroyInstance>(function); function = callback;
            }
            return result;
        }
        catch (Exception error) { Debug.LogError("[OpenXR lifetime] Resolve failed: " + error.Message); function = IntPtr.Zero; return -2; }
    }
    [MonoPInvokeCallback(typeof(CreateInstance))]
    static int Create(IntPtr info, out ulong instance)
    {
        instance = 0; Names names = null; IntPtr copy = IntPtr.Zero;
        try
        {
            if (info == IntPtr.Zero || nextCreate == null) return -2;
            uint count = unchecked((uint)Marshal.ReadInt32(info, CountOffset));
            if (count > 1024 || count > 0 && Marshal.ReadIntPtr(info, NamesOffset) == IntPtr.Zero) return -2;
            names = new Names(count, Marshal.ReadIntPtr(info, NamesOffset));
            copy = Allocate(InfoSize);
            var bytes = new byte[InfoSize]; Marshal.Copy(info, bytes, 0, bytes.Length); Marshal.Copy(bytes, 0, copy, bytes.Length);
            Marshal.WriteIntPtr(copy, NamesOffset, names.table);
            int result = nextCreate(copy, out instance);
            if (result >= 0 && instance != 0)
            {
                lock (sync) retained.Add(instance, names);
                Interlocked.Add(ref extensions, names.count); names = null;
                Debug.Log("[OpenXR lifetime] retained " + count + " names for instance " + instance);
            }
            return result;
        }
        catch (Exception error) { Debug.LogError("[OpenXR lifetime] Create failed: " + error.Message); return -2; }
        finally { if (copy != IntPtr.Zero) Free(copy); names?.Dispose(); }
    }
    [MonoPInvokeCallback(typeof(DestroyInstance))]
    static int Destroy(ulong instance)
    {
        try
        {
            if (nextDestroy == null) return -2;
            int result = nextDestroy(instance);
            if (result >= 0)
            {
                Names names = null;
                lock (sync) if (retained.TryGetValue(instance, out names)) retained.Remove(instance);
                if (names != null)
                {
                    Interlocked.Add(ref extensions, -names.count); names.Dispose();
                    Debug.Log("[OpenXR lifetime] released names after destroying instance " + instance);
                }
            }
            return result;
        }
        catch (Exception error) { Debug.LogError("[OpenXR lifetime] Destroy failed: " + error.Message); return -2; }
    }
    static IntPtr Allocate(int bytes) { var pointer = Marshal.AllocHGlobal(bytes); Interlocked.Increment(ref allocations); return pointer; }
    static void Free(IntPtr pointer) { Marshal.FreeHGlobal(pointer); Interlocked.Decrement(ref allocations); }
    sealed class Names : IDisposable
    {
        public readonly int count;
        public IntPtr table;
        readonly List<IntPtr> strings = new List<IntPtr>();
        public Names(uint length, IntPtr source)
        {
            count = (int)length;
            try
            {
                if (count > 0) table = Allocate(checked(count * IntPtr.Size));
                for (int i = 0; i < count; i++)
                {
                    var text = Marshal.ReadIntPtr(source, i * IntPtr.Size);
                    if (text == IntPtr.Zero) throw new ArgumentException("An extension name is null.");
                    int bytes = 0;
                    while (bytes < 1024 && Marshal.ReadByte(text, bytes) != 0) bytes++;
                    if (bytes == 1024) throw new ArgumentException("An extension name is not terminated.");
                    var contents = new byte[bytes + 1]; Marshal.Copy(text, contents, 0, contents.Length);
                    var owned = Allocate(contents.Length); strings.Add(owned); Marshal.Copy(contents, 0, owned, contents.Length);
                    Marshal.WriteIntPtr(table, i * IntPtr.Size, owned);
                }
            }
            catch { Dispose(); throw; }
        }
        public void Dispose()
        {
            foreach (var text in strings) Free(text); strings.Clear();
            if (table != IntPtr.Zero) { Free(table); table = IntPtr.Zero; }
        }
    }
#if UNITY_EDITOR
    public static void ResetForEditorChecks()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Editor checks must run outside Play Mode.");
        lock (sync) { foreach (var names in retained.Values) names.Dispose(); retained.Clear(); }
        extensions = 0; nextGetProc = null; nextCreate = null; nextDestroy = null;
    }
#endif
}
