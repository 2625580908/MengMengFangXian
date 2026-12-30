using System;
using System.Collections;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
using UnityEngine.XR.Interaction.Toolkit.UI;
using UnityEngine.XR.Management;

/// <summary>
/// Bridges the XRI hand pinch actions to the game's legacy world interactions.
/// The XRI UI module keeps ownership of UI clicks; this component only publishes
/// clicks when the hand ray is not currently over UI.
/// </summary>
[DefaultExecutionOrder(100)]
public sealed class VRPointerInput : MonoBehaviour
{
    public static event Action<RaycastHit> WorldClicked;

    private static VRPointerInput _instance;

    [SerializeField] private float maxRayDistance = 500f;
    [SerializeField] private float uiDistanceFromHead = 1.5f;
    [SerializeField] private float uiWidthMetres = 1.6f;

    private readonly List<NearFarInteractor> _handInteractors = new List<NearFarInteractor>();
    private readonly HashSet<Guid> _processedActions = new HashSet<Guid>();
    private Transform _xrRoot;
    private CuteDefense.Chapter2.ChapterTwoTabletop _chapterTwoTable;
    private readonly List<CuteDefense.Chapter2.ChapterTwoTabletop.PinchInput> menuPinches=new();
    private void ReleaseMenuPinches()
    {
        foreach(var p in menuPinches)
            if(p.source && ReferenceEquals(p.source.uiPressInput.bypass,p))p.source.uiPressInput.bypass=p.previous;
        menuPinches.Clear();
    }
    private Camera _xrCamera;
    private XRInteractionManager _xrInteractionManager;
    private XRUIInputModule _xrUiInputModule;
    private bool _rebindHandAnchors;
#if UNITY_ANDROID && !UNITY_EDITOR
    private bool _headTrackingWaitLogged, _headTrackingReadyLogged;
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
        WorldClicked = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        // PICO native libraries only exist on the Android player. XR automatic
        // startup is disabled in project settings so macOS Play Mode stays clean.
        XRManagerSettings manager = XRGeneralSettings.Instance != null ? XRGeneralSettings.Instance.Manager : null;
        if (manager != null && manager.activeLoader == null)
        {
            manager.InitializeLoaderSync();
            if (manager.activeLoader != null)
                manager.StartSubsystems();
        }
#endif

        if (_instance != null)
            return;

        GameObject host = new GameObject("[PICO] VR Pointer Input");
        DontDestroyOnLoad(host);
        _instance = host.AddComponent<VRPointerInput>();
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnEnable()
    {
#if PICO_MS_SDK && !UNITY_EDITOR
        UnityEngine.InputSystem.EnhancedTouch.EnhancedTouchSupport.Enable();
#endif
        SceneManager.sceneLoaded += OnSceneLoaded;
        StartCoroutine(ConfigureSceneNextFrame(SceneManager.GetActiveScene()));
    }

    private void OnDisable()
    {
        ReleaseMenuPinches();
        SceneManager.sceneLoaded -= OnSceneLoaded;
#if PICO_MS_SDK && !UNITY_EDITOR
        UnityEngine.InputSystem.EnhancedTouch.EnhancedTouchSupport.Disable();
#endif
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ReleaseMenuPinches();
#if !PICO_MS_SDK || UNITY_EDITOR
        DiscoverAndRetainXRServices(scene);
#endif
        StartCoroutine(ConfigureSceneNextFrame(scene));
    }

    private IEnumerator ConfigureSceneNextFrame(Scene scene)
    {
        yield return null;
#if PICO_MS_SDK && !UNITY_EDITOR
        if (!scene.IsValid() || !scene.isLoaded || scene != SceneManager.GetActiveScene())
            yield break;
        var window = FindFirstObjectByType<ByteDance.PICO.SpatialAdapter.SpatialCamera>();
        if (window != null && !window.WindowOpen && window.CurrentConfiguration != null)
            window.OpenWindow();
        Debug.Log($"[Cute Defense Spatial] {scene.name}: window={window != null && window.WindowOpen}, configuration={window?.CurrentConfiguration != null}");
        yield break;
#else
        DiscoverAndRetainXRServices(scene);

        if (_rebindHandAnchors && _xrRoot != null)
        {
            // A menu reload creates a new rig while the persistent old rig is
            // still alive. XRI may cache that old origin during Awake. Re-enable
            // after its destruction, then recreate the old rig's attach anchors.
            _xrRoot.gameObject.SetActive(true);
            foreach (NearFarInteractor interactor in _xrRoot.GetComponentsInChildren<NearFarInteractor>(true))
                interactor.attachTransform = interactor.interactionAttachController.GetOrCreateAnchorTransform();
            _rebindHandAnchors = false;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        while (this != null && isActiveAndEnabled && scene.IsValid() && scene.isLoaded)
        {
            if (HeadPoseTracked())
            {
                // Input tracking can become valid before TrackedPoseDriver updates the camera transform.
                yield return null;
                if (HeadPoseTracked()) break;
            }
            else
            {
                if (!_headTrackingWaitLogged)
                {
                    Debug.Log("[XR placement] Waiting for tracked head position and rotation");
                    _headTrackingWaitLogged = true;
                }
                yield return null;
            }
        }
        if (this == null || !isActiveAndEnabled || !scene.IsValid() || !scene.isLoaded)
            yield break;
        if (!_headTrackingReadyLogged)
        {
            Debug.Log("[XR placement] Tracked head ready; placing scene content");
            _headTrackingReadyLogged = true;
#if ENABLE_PICO_OPENXR_SDK && !USE_ROKID_OPENXR && !PICO_MS_SDK
            if (ByteDance.PICO.OpenXR.PassthroughFeature.isExtensionEnable)
            {
                ByteDance.PICO.OpenXR.PassthroughFeature.EnableVideoSeeThrough = true;
                Debug.Log("[PICO VST] Passthrough requested");
            }
            else
                Debug.LogWarning("[PICO VST] OpenXR passthrough extension unavailable");
#endif
        }
#endif

        if (IsGameplayScene(scene))
        {
            RemoveMenuCanvasesFromPersistentRig();
            if (TabletopLevel.Instance != null && _xrCamera != null)
            {
                TabletopLevel.Instance.Place(_xrCamera);
#if UNITY_EDITOR
                if (TabletopLevel.Instance.manipulation != null)
                {
                    _xrCamera.transform.LookAt(TabletopLevel.Instance.manipulation.handle.transform.position + Vector3.up * .15f);
                    _xrCamera.fieldOfView = 75f;
                }
#endif
                foreach (var camera in FindObjectsByType<Camera>(FindObjectsSortMode.None))
                    if (camera != _xrCamera) { camera.enabled = false; var listener = camera.GetComponent<AudioListener>(); if (listener != null) listener.enabled = false; }
            }
            else if (_xrCamera != null && FindFirstObjectByType<CuteDefense.Chapter2.ChapterTwoLayout>() is { } board)
            {
                _chapterTwoTable = board.GetComponent<CuteDefense.Chapter2.ChapterTwoTabletop>();
                if (!_chapterTwoTable) _chapterTwoTable = board.gameObject.AddComponent<CuteDefense.Chapter2.ChapterTwoTabletop>();
                _chapterTwoTable.Place(board, _xrRoot, _xrCamera);
            }
            else { AdoptGameplayCameraPose(scene); AdaptGameplayCanvases(scene); }
            DisableDuplicateEventSystems(scene);
        }

        if (_xrCamera != null) { _xrCamera.clearFlags = CameraClearFlags.SolidColor; _xrCamera.backgroundColor = Color.clear; }
        RenderSettings.skybox = null;
        var uiCamera = _xrCamera;
#if UNITY_EDITOR || UNITY_STANDALONE
        // Opening a gameplay scene directly does not create START's persistent XR camera.
        if (uiCamera == null) uiCamera = Camera.main;
#endif
        foreach (var ui in FindObjectsByType<DemoWorldUI>(FindObjectsInactive.Include))
            if (ui.gameObject.scene == scene && uiCamera != null) ui.Place(uiCamera);
        RefreshHandInteractors();
#if UNITY_ANDROID && !UNITY_EDITOR
        var runtime = XRGeneralSettings.Instance != null ? XRGeneralSettings.Instance.Manager : null;
        var handSystems = new List<UnityEngine.XR.Hands.XRHandSubsystem>();
        SubsystemManager.GetSubsystems(handSystems);
        int runningHands = handSystems.FindAll(system => system.running).Count;
        Debug.Log($"[Chapter1 XR] scene={scene.name}, loader={runtime?.activeLoader?.GetType().FullName ?? "none"}, handSubsystems={runningHands}, interactors={_handInteractors.Count}");
#endif
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static bool HeadPoseTracked()
    {
        var head = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.Head);
        const UnityEngine.XR.InputTrackingState pose = UnityEngine.XR.InputTrackingState.Position | UnityEngine.XR.InputTrackingState.Rotation;
        return head.isValid && head.TryGetFeatureValue(UnityEngine.XR.CommonUsages.isTracked, out bool tracked) && tracked &&
            head.TryGetFeatureValue(UnityEngine.XR.CommonUsages.trackingState, out UnityEngine.XR.InputTrackingState state) && (state & pose) == pose;
    }
#endif

    private void Update()
    {
#if PICO_MS_SDK && !UNITY_EDITOR
        foreach (var touch in UnityEngine.InputSystem.EnhancedTouch.Touch.activeTouches)
        {
            var input = ByteDance.PICO.SpatialAdapter.SpatialInputSupport.GetInputState(touch);
            var target = input.targetObject;
            if (target == null) continue;
            var button = target.GetComponentInParent<Button>();
            if (button != null)
            {
                if (input.phase == UnityEngine.InputSystem.TouchPhase.Ended && button.IsActive() && button.IsInteractable())
                    button.onClick.Invoke();
            }
            else if (input.phase == UnityEngine.InputSystem.TouchPhase.Began)
            {
                var offset = input.currentPosition - input.devicePosition;
                if (offset.sqrMagnitude > .000001f)
                    PublishFirstWorldHit(new Ray(input.devicePosition, offset.normalized));
            }
        }
#else
        _processedActions.Clear();
        bool chapterTwo = SceneManager.GetActiveScene().name.StartsWith("Chapter2_", StringComparison.Ordinal);

        for (int i = 0; i < _handInteractors.Count; i++)
        {
            NearFarInteractor interactor = _handInteractors[i];
            if (interactor == null || !interactor.isActiveAndEnabled)
                continue;
            bool controller = interactor.transform.parent != null && interactor.transform.parent.name.Contains("Controller");
            if (_chapterTwoTable)
            {
                _chapterTwoTable.Input(interactor, controller);
                continue;
            }

            InputAction action = interactor.selectInput.inputActionReferencePerformed != null
                ? interactor.selectInput.inputActionReferencePerformed.action
                : interactor.selectInput.inputActionPerformed;

            if (TabletopLevel.Instance != null)
            {
                if (TabletopLevel.Instance.manipulation == null)
                {
                    var legacy = interactor.GetComponent<LegacyTabletopPointer>();
                    if (legacy == null) legacy = interactor.gameObject.AddComponent<LegacyTabletopPointer>();
                    legacy.Process(interactor, controller ? interactor.uiPressInput.ReadWasPerformedThisFrame() : interactor.selectInput.ReadWasPerformedThisFrame(),
                        controller ? interactor.uiPressInput.ReadIsPerformed() : interactor.selectInput.ReadIsPerformed(), hit => WorldClicked?.Invoke(hit));
                    continue;
                }
                var pointer = interactor.GetComponent<TabletopPointer>();
                if (pointer == null) pointer = interactor.gameObject.AddComponent<TabletopPointer>();
                // Hand Select is an ObjectReference reader, not the fallback controller InputAction.
                pointer.Process(interactor, controller ? interactor.uiPressInput.ReadWasPerformedThisFrame() : interactor.selectInput.ReadWasPerformedThisFrame(),
                    controller ? interactor.uiPressInput.ReadIsPerformed() : interactor.selectInput.ReadIsPerformed(), hit => WorldClicked?.Invoke(hit));
                continue;
            }
            bool pressed = chapterTwo
                ? (controller ? interactor.uiPressInput.ReadWasPerformedThisFrame() : interactor.selectInput.ReadWasPerformedThisFrame())
                : action != null && _processedActions.Add(action.id) && action.WasPressedThisFrame();
            if (!pressed)
                continue;

            if (interactor.TryGetCurrentUIRaycastResult(out RaycastResult uiHit) && uiHit.isValid)
                continue;

            Transform origin = ((IXRRayProvider)interactor).GetOrCreateRayOrigin();
            PublishFirstWorldHit(new Ray(origin.position, origin.forward));
        }

#if UNITY_EDITOR || UNITY_STANDALONE
        // Desktop fallback keeps iteration possible without a headset. It uses the
        // default OS cursor and never restores the old oversized hoof texture.
        if(Mouse.current!=null && _chapterTwoTable && Camera.main && Application.isFocused)
        {
            var mouse=Mouse.current;
            var ray=Camera.main.ScreenPointToRay(mouse.position.ReadValue());
            float distance=float.PositiveInfinity;
            if(EventSystem.current && EventSystem.current.IsPointerOverGameObject(mouse.deviceId))
                distance=0;
            _chapterTwoTable.MouseAim(ray,distance,mouse.leftButton.wasPressedThisFrame);
        }
        else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            if (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject())
            {
                Camera camera = Camera.main;
                if (camera != null)
                    PublishFirstWorldHit(camera.ScreenPointToRay(Mouse.current.position.ReadValue()));
            }
        }
#endif
#endif
    }

    private void PublishFirstWorldHit(Ray ray)
    {
        if (_chapterTwoTable)
        {
            bool bridge=_chapterTwoTable.Pick(ray,maxRayDistance,out var hit);
            var tower=_chapterTwoTable.PickDefense(ray,bridge?hit.distance:maxRayDistance,out var animal);
            if(tower)_chapterTwoTable.SelectDefense(tower,animal.collider);
            else if(bridge)
                _chapterTwoTable.GetComponent<CuteDefense.Chapter2.ChapterTwoLayout>().Toggle(hit.collider.GetComponent<CuteDefense.Chapter2.ChapterTwoTouch>().index);
            return;
        }
        RaycastHit[] hits = Physics.RaycastAll(ray, maxRayDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        if (hits.Length == 0)
            return;

        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        bool chapterTwo = SceneManager.GetActiveScene().name.StartsWith("Chapter2_", StringComparison.Ordinal);
        RaycastHit fallbackHit = default;
        bool hasFallbackHit = false;
        for (int i = 0; i < hits.Length; i++)
        {
            if (_xrRoot != null && hits[i].transform.IsChildOf(_xrRoot))
                continue;

            if (!hasFallbackHit)
            {
                fallbackHit = hits[i];
                hasFallbackHit = true;
            }

            Transform hitTransform = hits[i].transform;
            // In the second chapter only route switches are selectable. Large
            // tower range colliders should not consume a ray meant for a bridge.
            if (chapterTwo)
            {
                if (hitTransform.GetComponentInParent<SwitchPathTrigger>() != null &&
                    (hits[i].collider.gameObject.layer == LayerMask.NameToLayer("Lu")))
                {
                    WorldClicked?.Invoke(hits[i]);
                    return;
                }
                continue;
            }
            bool isGameplayTarget = hitTransform.GetComponentInParent<TabletopHitProxy>()?.target != null ||
                                    hitTransform.GetComponentInParent<TurretLevel>() != null ||
                                    hitTransform.GetComponentInParent<SwitchPathTrigger>() != null ||
                                    hitTransform.CompareTag("Player");
            if (isGameplayTarget)
            {
                WorldClicked?.Invoke(hits[i]);
                return;
            }
        }

        if (hasFallbackHit)
            WorldClicked?.Invoke(fallbackHit);
    }

    private void DiscoverAndRetainXRServices(Scene loadedScene)
    {
        XROrigin[] origins = FindObjectsByType<XROrigin>(FindObjectsInactive.Include);
        XROrigin loadedOrigin = FindInScene(origins, loadedScene);
        if (loadedOrigin != null && (_xrRoot == null || loadedOrigin.transform != _xrRoot))
        {
            if (_xrRoot != null)
            {
                loadedOrigin.gameObject.SetActive(false);
                // XRI creates stabilization anchors under the first origin it
                // finds, which can still be the previous persistent rig here.
                foreach (InteractionCasterBase caster in loadedOrigin.GetComponentsInChildren<InteractionCasterBase>(true))
                {
                    Transform anchor = caster.effectiveCastOrigin;
                    if (anchor != null && anchor != caster.castOrigin)
                        anchor.SetParent(loadedOrigin.transform, true);
                }
                _rebindHandAnchors = true;
                Destroy(_xrRoot.gameObject);
            }
            _xrRoot = loadedOrigin.transform;
            _xrCamera = loadedOrigin.Camera;
            DontDestroyOnLoad(_xrRoot.gameObject);
        }
        else if (_xrRoot == null && origins.Length > 0)
        {
            _xrRoot = origins[0].transform;
            _xrCamera = origins[0].Camera;
            DontDestroyOnLoad(_xrRoot.gameObject);
        }

        XRInteractionManager[] managers = FindObjectsByType<XRInteractionManager>(FindObjectsInactive.Include);
        XRInteractionManager loadedManager = FindInScene(managers, loadedScene);
        if (loadedManager != null && loadedManager != _xrInteractionManager)
        {
            if (_xrInteractionManager != null)
                Destroy(_xrInteractionManager.gameObject);
            _xrInteractionManager = loadedManager;
            DontDestroyOnLoad(_xrInteractionManager.gameObject);
        }
        else if (_xrInteractionManager == null && managers.Length > 0)
        {
            _xrInteractionManager = managers[0];
            DontDestroyOnLoad(_xrInteractionManager.gameObject);
        }

        XRUIInputModule[] inputModules = FindObjectsByType<XRUIInputModule>(FindObjectsInactive.Include);
        XRUIInputModule loadedInputModule = FindInScene(inputModules, loadedScene);
        if (loadedInputModule != null && loadedInputModule != _xrUiInputModule)
        {
            if (_xrUiInputModule != null)
                Destroy(_xrUiInputModule.gameObject);
            _xrUiInputModule = loadedInputModule;
            DontDestroyOnLoad(_xrUiInputModule.gameObject);
        }
        else if (_xrUiInputModule == null && inputModules.Length > 0)
        {
            _xrUiInputModule = inputModules[0];
            DontDestroyOnLoad(_xrUiInputModule.gameObject);
        }
    }

    private static T FindInScene<T>(T[] components, Scene scene) where T : Component
    {
        for (int i = 0; i < components.Length; i++)
        {
            if (components[i] != null && components[i].gameObject.scene == scene)
                return components[i];
        }

        return null;
    }

    private void RefreshHandInteractors()
    {
        _handInteractors.Clear();
        NearFarInteractor[] interactors = FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include);
        for (int i = 0; i < interactors.Length; i++)
        {
            Transform parent = interactors[i].transform.parent;
            bool hand = parent != null && parent.name.Contains("Hand Interactor");
            bool controller = parent != null && parent.name.Contains("Controller");
            if (hand || controller)
            {
                _handInteractors.Add(interactors[i]);
                if(hand && SceneManager.GetActiveScene().name=="START" && !menuPinches.Exists(p=>p.source==interactors[i]))
                {
                    var p=new CuteDefense.Chapter2.ChapterTwoTabletop.PinchInput{source=interactors[i],previous=interactors[i].uiPressInput.bypass};
                    menuPinches.Add(p);interactors[i].uiPressInput.bypass=p;
                }
                bool unifiedPointer = TabletopLevel.Instance != null && TabletopLevel.Instance.manipulation != null;
                // Keep the XRI line renderer, but feed it the gameplay pointer's hit.
                bool useXriVisual = controller || TabletopLevel.Instance == null || unifiedPointer;
                var pointer = interactors[i].GetComponent<TabletopPointer>();
                if (unifiedPointer)
                {
                    if (pointer == null) pointer = interactors[i].gameObject.AddComponent<TabletopPointer>();
                    pointer.BindRay(interactors[i]);
                }
                CurveInteractionCaster caster = interactors[i].GetComponent<CurveInteractionCaster>();
                if (caster != null)
                    caster.castDistance = TabletopLevel.Instance != null ? TabletopAim.MaxDistance : maxRayDistance;
                foreach (var visual in interactors[i].GetComponentsInChildren<MonoBehaviour>(true))
                    if (visual.GetType().Name == "CurveVisualController" || visual.GetType().Name == "XRInteractorLineVisual")
                    {
                        visual.enabled = useXriVisual;
                        if (visual is CurveVisualController curve)
                        {
                            curve.curveInteractionDataProvider = unifiedPointer ? pointer : interactors[i];
                            if (unifiedPointer)
                            {
                                curve.extendLineToEmptyHit = true;
                                curve.lineDynamicsMode = LineDynamicsMode.Traditional;
                                curve.maxVisualCurveDistance = TabletopAim.MaxDistance;
                            }
                        }
                    }
                foreach (var oldLine in interactors[i].GetComponentsInChildren<LineRenderer>(true))
                {
                    oldLine.enabled = useXriVisual;
                    if (hand) ApplyVstHandRayMaterial(oldLine);
                }
                if (pointer != null) pointer.ClearVisual();
                var legacy = interactors[i].GetComponent<LegacyTabletopPointer>();
                if (legacy != null) legacy.ClearVisual();
                if (!hand) continue;
                foreach (Transform visual in parent.GetComponentsInChildren<Transform>(true))
                {
                    if (visual.name == "Pinch Point Stabilized")
                        foreach (var behaviour in visual.GetComponents<MonoBehaviour>())
                            if (behaviour.GetType().Name == "HideObjectWhenInteractorBlocked") behaviour.enabled = !unifiedPointer;
                    if (visual.name == "Pinch Visual") visual.gameObject.SetActive(true);
                }
            }
        }
    }

    private Material _vstHandRayMaterial;

    internal static bool ApplyVstHandRayMaterial(LineRenderer line)
    {
#if ENABLE_PICO_OPENXR_SDK && !USE_ROKID_OPENXR && !PICO_MS_SDK
        if (_instance == null) return false;
        if (_instance._vstHandRayMaterial == null)
        {
            var shader = Resources.Load<Shader>("HandRayVst");
            if (shader == null || !shader.isSupported) return false;
            _instance._vstHandRayMaterial = new Material(shader) { name = "PICO VST Hand Ray" };
        }
        line.sharedMaterial = _instance._vstHandRayMaterial;
        return true;
#else
        return false;
#endif
    }

    private void OnDestroy()
    {
        if (_vstHandRayMaterial != null) Destroy(_vstHandRayMaterial);
    }

#if UNITY_EDITOR
    // Called explicitly by the Level4 verification runner after START -> Level4.
    public static int VerifyGameplayHandRays()
    {
        if (_instance == null || TabletopLevel.Instance == null || TabletopLevel.Instance.manipulation == null)
            throw new InvalidOperationException("Hand-ray check requires the gameplay rig and manipulation tabletop.");
        int visuals = 0;
        foreach (var interactor in _instance._handInteractors)
        {
            if (interactor == null || interactor.transform.parent == null || !interactor.transform.parent.name.Contains("Hand Interactor")) continue;
            foreach (var visual in interactor.GetComponentsInChildren<MonoBehaviour>(true))
                if (visual.GetType().Name == "CurveVisualController" || visual.GetType().Name == "XRInteractorLineVisual")
                {
                    if (!visual.enabled) throw new InvalidOperationException("Gameplay disabled the tracked hand ray: " + interactor.name);
                    if (visual is CurveVisualController curve && curve.curveInteractionDataProvider is not TabletopPointer)
                        throw new InvalidOperationException("Hand ray is not using tabletop hit results: " + interactor.name);
                    visuals++;
                }
        }
        if (visuals < 2) throw new InvalidOperationException("Expected left and right hand-ray visuals after scene transition.");
        return visuals;
    }
#endif

    private void RemoveMenuCanvasesFromPersistentRig()
    {
        if (_xrRoot == null)
            return;

        Canvas[] rigCanvases = _xrRoot.GetComponentsInChildren<Canvas>(true);
        for (int i = 0; i < rigCanvases.Length; i++)
            Destroy(rigCanvases[i].gameObject);
    }

    private bool IsGameplayScene(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded)
            return false;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.GetComponentInChildren<TabletopLevel>(true) != null ||
                root.GetComponentInChildren<TurretUpgrade>(true) != null ||
                root.GetComponentInChildren<SwitchPathTrigger>(true) != null)
                return true;
        }

        return false;
    }

    private void AdoptGameplayCameraPose(Scene scene)
    {
        if (_xrRoot == null || _xrCamera == null)
            return;

        Camera referenceCamera = null;
        List<Camera> sceneCameras = new List<Camera>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Camera[] cameras = root.GetComponentsInChildren<Camera>(true);
            for (int i = 0; i < cameras.Length; i++)
            {
                if (cameras[i] == _xrCamera)
                    continue;

                sceneCameras.Add(cameras[i]);
                if (cameras[i].enabled && (referenceCamera == null || cameras[i].CompareTag("MainCamera")))
                {
                    referenceCamera = cameras[i];
                }
            }
        }

        if (referenceCamera == null)
            return;

        Vector3 flatForward = Vector3.ProjectOnPlane(referenceCamera.transform.forward, Vector3.up);
        if (flatForward.sqrMagnitude < 0.001f)
            flatForward = Vector3.forward;
        flatForward.Normalize();

        // Desktop cameras use a 22-degree FOV from far above the level. A headset
        // has a wide FOV and owns camera pitch, so copying that position leaves
        // the board tiny and far below the player's line of sight.
        Bounds board = new Bounds();
        bool hasBoard = false;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (NavMeshSurface surface in root.GetComponentsInChildren<NavMeshSurface>())
            {
                foreach (Renderer renderer in surface.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!hasBoard) { board = renderer.bounds; hasBoard = true; }
                    else board.Encapsulate(renderer.bounds);
                }
            }
        }
        if (!hasBoard)
        {
            Debug.LogWarning("Cannot frame gameplay: no road geometry found.", this);
            return;
        }

        Vector3 right = Vector3.Cross(Vector3.up, flatForward);
        Vector3 extents = board.extents;
        float halfWidth = Mathf.Abs(right.x) * extents.x + Mathf.Abs(right.z) * extents.z;
        float halfDepth = Mathf.Abs(flatForward.x) * extents.x + Mathf.Abs(flatForward.z) * extents.z;
        float distance = halfDepth + Mathf.Max(halfWidth, extents.y) / Mathf.Tan(30f * Mathf.Deg2Rad) + 1f;
        Vector3 targetPosition = board.center - flatForward * distance + Vector3.up * distance * 0.2f;
        XROrigin origin = _xrRoot.GetComponent<XROrigin>();
        if (origin != null)
        {
            if (flatForward.sqrMagnitude > 0.001f)
                origin.MatchOriginUpCameraForward(Vector3.up, flatForward.normalized);
            origin.MoveCameraToWorldLocation(targetPosition);
        }
        _xrCamera.nearClipPlane = 0.05f;
        _xrCamera.farClipPlane = Mathf.Max(_xrCamera.farClipPlane, distance + board.size.magnitude + 20f);
        Debug.Log($"[PICO] Framed {scene.name}: board={board}, head={targetPosition}");

        for (int i = 0; i < sceneCameras.Count; i++)
        {
            sceneCameras[i].enabled = false;
            if (sceneCameras[i].CompareTag("MainCamera"))
                sceneCameras[i].tag = "Untagged";
            AudioListener listener = sceneCameras[i].GetComponent<AudioListener>();
            if (listener != null)
                listener.enabled = false;
        }
    }

    private void AdaptGameplayCanvases(Scene scene)
    {
        if (_xrCamera == null)
            return;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Canvas[] canvases = root.GetComponentsInChildren<Canvas>(true);
            for (int i = 0; i < canvases.Length; i++)
            {
                Canvas canvas = canvases[i];
                // Nested canvases inherit their root's transform. Scaling each
                // one independently makes buttons tiny or puts panels on top of each other.
                if (!canvas.isRootCanvas || canvas.renderMode == RenderMode.WorldSpace)
                    continue;

                canvas.renderMode = RenderMode.WorldSpace;
                canvas.worldCamera = _xrCamera;

                GraphicRaycaster desktopRaycaster = canvas.GetComponent<GraphicRaycaster>();
                if (desktopRaycaster != null)
                    desktopRaycaster.enabled = false;
                if (canvas.GetComponent<TrackedDeviceGraphicRaycaster>() == null)
                    canvas.gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();

                VRCanvasFollower follower = canvas.GetComponent<VRCanvasFollower>();
                if (follower == null)
                    follower = canvas.gameObject.AddComponent<VRCanvasFollower>();
                follower.Configure(_xrCamera.transform, uiDistanceFromHead, uiWidthMetres);

                // Decorative screen-sized graphics must not consume hand rays
                // intended for towers and route switches behind the HUD.
                foreach (Graphic graphic in canvas.GetComponentsInChildren<Graphic>(true))
                    if (graphic.GetComponentInParent<Selectable>() == null)
                        graphic.raycastTarget = false;
            }
        }
    }

    private void DisableDuplicateEventSystems(Scene scene)
    {
        if (_xrUiInputModule == null)
            return;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            EventSystem[] systems = root.GetComponentsInChildren<EventSystem>(true);
            for (int i = 0; i < systems.Length; i++)
            {
                if (systems[i] == _xrUiInputModule.GetComponent<EventSystem>())
                    continue;

                BaseInputModule[] modules = systems[i].GetComponents<BaseInputModule>();
                for (int j = 0; j < modules.Length; j++)
                    modules[j].enabled = false;
                systems[i].enabled = false;
            }
        }
    }
}

/// <summary>Places a converted screen canvas at a stable, readable world pose.</summary>
public sealed class VRCanvasFollower : MonoBehaviour
{
    private Transform _head;
    private float _distance;
    private float _widthMetres;

    public void Configure(Transform head, float distance, float widthMetres)
    {
        _head = head;
        _distance = distance;
        _widthMetres = widthMetres;
        ApplyPose();
    }

    private void ApplyPose()
    {
        if (_head == null)
            return;

        RectTransform rect = transform as RectTransform;
        float pixelWidth = rect != null ? Mathf.Max(1f, rect.rect.width) : 1920f;
        float scale = _widthMetres / pixelWidth;
        // Keep the HUD below the board and stable as the player looks around.
        // Position only on configuration; following every head movement makes
        // ray targets move away while the player aims at them.
        Vector3 forward = Vector3.ProjectOnPlane(_head.forward, Vector3.up).normalized;
        Quaternion rotation = Quaternion.LookRotation(forward, Vector3.up) * Quaternion.Euler(5f, 0f, 0f);
        transform.position = _head.position + rotation * Vector3.forward * _distance;
        transform.rotation = rotation;
        transform.localScale = Vector3.one * scale;
    }
}
