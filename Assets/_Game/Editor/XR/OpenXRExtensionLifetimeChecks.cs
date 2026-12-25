using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

// Explicit ABI/ownership checks against native-call-shaped managed stubs; no scene or SDK edits.
public static class OpenXRExtensionLifetimeChecks
{
    static readonly OpenXRExtensionLifetime.GetProc resolver = GetProc;
    static readonly OpenXRExtensionLifetime.CreateInstance create = FakeCreate;
    static readonly OpenXRExtensionLifetime.DestroyInstance destroy = FakeDestroy;
    static IntPtr retainedTable;
    static int retainedCount, createResult, destroyResult, checks;
    static ulong handle = 1;
    static int GetProc(ulong instance, IntPtr name, out IntPtr function)
    {
        string command = Marshal.PtrToStringAnsi(name);
        function = command == "xrCreateInstance" ? Marshal.GetFunctionPointerForDelegate(create) : command == "xrDestroyInstance" ? Marshal.GetFunctionPointerForDelegate(destroy) : IntPtr.Zero;
        return function == IntPtr.Zero ? -7 : 0;
    }
    static int FakeCreate(IntPtr info, out ulong instance)
    {
        retainedCount = Marshal.ReadInt32(info, OpenXRExtensionLifetime.CountOffset);
        retainedTable = Marshal.ReadIntPtr(info, OpenXRExtensionLifetime.NamesOffset);
        instance = createResult >= 0 ? handle++ : 0;
        return createResult;
    }
    static int FakeDestroy(ulong instance)
    {
        if (retainedCount > 0) Check(Read(retainedTable, 0).StartsWith("XR_"), "Names remain valid during downstream destruction");
        return destroyResult;
    }
    static T Resolve<T>(OpenXRExtensionLifetime.GetProc getProc, string name) where T : Delegate
    {
        var text = Marshal.StringToHGlobalAnsi(name);
        try { Check(getProc(0, text, out IntPtr function) == 0, "Resolve " + name); return Marshal.GetDelegateForFunctionPointer<T>(function); }
        finally { Marshal.FreeHGlobal(text); }
    }
    static string Read(IntPtr names, int index) => Marshal.PtrToStringUTF8(Marshal.ReadIntPtr(names, index * IntPtr.Size));
    static void Check(bool condition, string message) { checks++; if (!condition) throw new InvalidOperationException(message); }
    public static void Run()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Run in an idle batch Editor.");
        OpenXRExtensionLifetime.ResetForEditorChecks(); checks = 0; createResult = destroyResult = 0;
        try
        {
            Check(OpenXRExtensionLifetime.InfoSize == 328 && OpenXRExtensionLifetime.CountOffset == 312 && OpenXRExtensionLifetime.NamesOffset == 320, "64-bit OpenXR instance layout matches native disassembly");
            var getProc = Marshal.GetDelegateForFunctionPointer<OpenXRExtensionLifetime.GetProc>(
                OpenXRExtensionLifetime.WrapGetProc(Marshal.GetFunctionPointerForDelegate(resolver)));
            var wrappedCreate = Resolve<OpenXRExtensionLifetime.CreateInstance>(getProc, "xrCreateInstance");
            var wrappedDestroy = Resolve<OpenXRExtensionLifetime.DestroyInstance>(getProc, "xrDestroyInstance");
            ulong instance;
            var inputs = new Inputs("XR_EXT_hand_interaction", "XR_TEST_扩展");
            var originalTable = inputs.table;
            Check(wrappedCreate(inputs.info, out instance) == 0 && instance != 0, "Create is forwarded");
            Check(retainedTable != originalTable, "Array storage is independently owned");
            Check(Marshal.ReadIntPtr(retainedTable) != Marshal.ReadIntPtr(originalTable), "String storage is independently owned");
            Check(OpenXRExtensionLifetime.CopiedExtensionCount == 2 && OpenXRExtensionLifetime.HasRetainedNames, "Live diagnostics reflect retained names");
            inputs.Dispose(); GC.Collect(); GC.WaitForPendingFinalizers();
            Check(Read(retainedTable, 0) == "XR_EXT_hand_interaction" && Read(retainedTable, 1) == "XR_TEST_扩展", "Names remain byte-correct after caller storage is freed and GC runs");
            Check(OpenXRExtensionLifetime.NativeAllocationCount == 3, "Only two strings and their pointer array remain");
            destroyResult = -2;
            Check(wrappedDestroy(instance) == -2 && OpenXRExtensionLifetime.NativeAllocationCount == 3, "Failed destruction keeps live instance storage");
            destroyResult = 0;
            Check(wrappedDestroy(instance) == 0 && OpenXRExtensionLifetime.NativeAllocationCount == 0 && OpenXRExtensionLifetime.RetainedInstanceCount == 0, "Successful destruction releases storage exactly after downstream return");
            using (inputs = new Inputs("XR_EXT_hand_interaction"))
            {
                createResult = -2;
                Check(wrappedCreate(inputs.info, out instance) == -2 && instance == 0, "Create failure is preserved");
                Check(OpenXRExtensionLifetime.NativeAllocationCount == 0 && !OpenXRExtensionLifetime.HasRetainedNames, "Failed creation releases all copies");
            }
            createResult = 0;
            using (inputs = new Inputs())
            {
                Check(wrappedCreate(inputs.info, out instance) == 0 && retainedCount == 0 && retainedTable == IntPtr.Zero, "Zero-extension input passes through without names");
                Check(OpenXRExtensionLifetime.NativeAllocationCount == 0, "Zero-extension creation retains no native allocation");
                Check(wrappedDestroy(instance) == 0 && OpenXRExtensionLifetime.RetainedInstanceCount == 0, "Zero-extension instance destruction completes");
            }
            Debug.Log("OPENXR_EXTENSION_LIFETIME_CHECKS_PASS assertions=" + checks);
        }
        finally { OpenXRExtensionLifetime.ResetForEditorChecks(); }
    }
    sealed class Inputs : IDisposable
    {
        public readonly IntPtr info, table;
        readonly List<IntPtr> strings = new List<IntPtr>();
        public Inputs(params string[] names)
        {
            info = Marshal.AllocHGlobal(OpenXRExtensionLifetime.InfoSize);
            Marshal.Copy(new byte[OpenXRExtensionLifetime.InfoSize], 0, info, OpenXRExtensionLifetime.InfoSize);
            table = names.Length > 0 ? Marshal.AllocHGlobal(names.Length * IntPtr.Size) : IntPtr.Zero;
            for (int i = 0; i < names.Length; i++)
            {
                var bytes = Encoding.UTF8.GetBytes(names[i] + "\0"); var text = Marshal.AllocHGlobal(bytes.Length);
                strings.Add(text); Marshal.Copy(bytes, 0, text, bytes.Length); Marshal.WriteIntPtr(table, i * IntPtr.Size, text);
            }
            Marshal.WriteInt32(info, OpenXRExtensionLifetime.CountOffset, names.Length);
            Marshal.WriteIntPtr(info, OpenXRExtensionLifetime.NamesOffset, table);
        }
        public void Dispose() { foreach (var text in strings) Marshal.FreeHGlobal(text); if (table != IntPtr.Zero) Marshal.FreeHGlobal(table); Marshal.FreeHGlobal(info); }
    }
}
