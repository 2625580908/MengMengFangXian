using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.Hands;

namespace CuteDefense.Chapter2
{
    // NavMeshData has no scale transform. Keep gameplay in baked coordinates
    // and map the entire tracked space (eyes AND hands) into those coordinates.
    public sealed class ChapterTwoTabletop : MonoBehaviour
    {
        // 1-2 handle: 1.66278 x 8.90076 x .064 = .947 m at full size.
        const float FullWidth = .947f;
        Transform rig;
        Camera head;
        ChapterTwoLayout layout;
        Bounds baseBounds;
        Bounds[] groundLayers;
        TabletopHandle groundFeedback;
        Vector3 focus, initialPosition, initialScale;
        Quaternion initialRotation;
        float initialNear, initialFar, sceneSpan, ratio = .75f;
        public float UnitsPerMetre => sceneSpan / (FullWidth * ratio);
        public float WidthMetres => sceneSpan / rig.lossyScale.x;
        Transform first, second;
        Vector3 firstLocal, direction, pivotLocal;
        float startRatio;
        Quaternion startRotation;
        RectTransform hud;
        Quaternion boardView;
        readonly List<XRHandSubsystem> handSystems=new();
        readonly HashSet<NearFarInteractor> waitRelease=new();
        readonly Dictionary<NearFarInteractor,Transform> rayAnchors=new();
        Transform modal;
        Vector3 modalPosition;
        readonly Dictionary<NearFarInteractor, PinchInput> inputs = new();
        readonly Dictionary<NearFarInteractor, LineRenderer> rays = new();
        ChapterTwoTouch[] targets;
        ChapterTwoDefense[] defenders;
        ChapterTwoDefensePanel defensePanel;
        Transform bridgeHand;
        int bridgeIndex;
        Vector3 grabPoint;
        float grabDistance;
        bool dragCommitted;
        Material rayMaterial;
        internal sealed class PinchInput : IXRInputButtonReader
        {
            public NearFarInteractor source;
            public Transform pose,original;
            public InteractionCasterBase caster;
            public bool stabilized;
            public IXRInputButtonReader previous;
            public bool blocked;
            public bool ReadIsPerformed() => !blocked && source.selectInput.ReadIsPerformed();
            public bool ReadWasPerformedThisFrame() => !blocked && source.selectInput.ReadWasPerformedThisFrame();
            public bool ReadWasCompletedThisFrame() => source.selectInput.ReadWasCompletedThisFrame();
            public float ReadValue() => ReadIsPerformed() ? 1f : 0f;
            public bool TryReadValue(out float value) { value = ReadValue(); return true; }
        }

        public void Place(ChapterTwoLayout board, Transform origin, Camera camera)
        {
            if (rig) return;
            layout = board; rig = origin; head = camera;
            targets=FindObjectsByType<ChapterTwoTouch>();
            defenders=FindObjectsByType<ChapterTwoDefense>();
            defensePanel=board.forestHud.bar.transform.parent.GetComponentInChildren<ChapterTwoDefensePanel>(true);
            initialPosition = rig.position; initialRotation = rig.rotation; initialScale = rig.localScale;
            initialNear = head.nearClipPlane; initialFar = head.farClipPlane;
            var deck = GameObject.Find("Cream coping").GetComponent<Renderer>();
            baseBounds = deck.bounds;
            var layers=new List<Bounds>();
            foreach(var r in deck.transform.parent.GetComponentsInChildren<MeshRenderer>())
                if(r.name=="Cream coping" || r.name=="Slate plinth" || r.name=="Glazed inner edge" || r.name=="Celadon water garden")
                    layers.Add(r.bounds);
            groundLayers=layers.ToArray();
            sceneSpan = Mathf.Max(baseBounds.size.x, baseBounds.size.z);
            var art = deck.transform.parent.parent;
            var bounds = baseBounds;
            foreach (var renderer in art.GetComponentsInChildren<MeshRenderer>()) bounds.Encapsulate(renderer.bounds);
            focus = baseBounds.center;
            focus.y = bounds.center.y;
            var desktop = System.Array.Find(board.gameObject.scene.GetRootGameObjects(),
                root => root.GetComponentInChildren<Camera>() != null)?.GetComponentInChildren<Camera>();
            var forward = Flat(desktop ? desktop.transform.forward : Vector3.forward);
            boardView = Quaternion.LookRotation(forward);
            rig.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(Flat(head.transform.forward),forward,Vector3.up),Vector3.up) * rig.rotation;
            rig.localScale = Vector3.one * UnitsPerMetre;
            // Use the full visible slab (including its raised water and side faces).
            var outline=new GameObject("Board ground selection");
            outline.transform.SetParent(transform,true);
            outline.transform.position=baseBounds.center;
            groundFeedback=outline.AddComponent<TabletopHandle>();
            groundFeedback.WidthScale=UnitsPerMetre;
            groundFeedback.ConfigureEdge(new Bounds(Vector3.zero,baseBounds.size),.0015f*UnitsPerMetre,false);
            rig.position += focus - forward * (.9f * UnitsPerMetre) + Vector3.up * (.35f * UnitsPerMetre) - head.transform.position;
            head.nearClipPlane = .01f * UnitsPerMetre;
            head.farClipPlane = 20f * UnitsPerMetre;
            foreach (var c in FindObjectsByType<Camera>(FindObjectsSortMode.None))
                if (c != head && c.gameObject.scene == board.gameObject.scene)
                {
                    c.enabled = false;
                    if (c.CompareTag("MainCamera")) c.tag = "Untagged";
                    if (c.TryGetComponent<AudioListener>(out var listener)) listener.enabled = false;
                }
            ConfigureHud();
            PositionHud();
            Debug.Log($"[Chapter2 tabletop] {board.levelKey} board={WidthMetres:F3}m forward=0.90m below=0.35m");
        }

        static Vector3 Flat(Vector3 value)
        {
            value.y = 0;
            return value.sqrMagnitude < .00001f ? Vector3.forward : value.normalized;
        }

        void ConfigureHud()
        {
            var canvas = layout.startButton.GetComponentInParent<Canvas>().rootCanvas;
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = head;
            if (canvas.TryGetComponent<CanvasScaler>(out var scaler)) scaler.enabled = false;
            if (canvas.TryGetComponent<GraphicRaycaster>(out var legacy)) legacy.enabled = false;
            if (!canvas.TryGetComponent<TrackedDeviceGraphicRaycaster>(out var tracked))
                tracked = canvas.gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();
            tracked.checkFor3DOcclusion = false;
            hud = (RectTransform)canvas.transform;
            hud.sizeDelta = layout.forestHud ? new Vector2(540, 240) : new Vector2(540, 212);
            // One compact panel with large hit areas; never stretch it to the XR eye texture.
            hud.pivot = new Vector2(.5f, .5f);
            if (!layout.forestHud) layout.back.GetComponent<RectTransform>().anchoredPosition = new Vector2(-131,-18);
            var settlement = (RectTransform)layout.settlement.transform;
            settlement.SetAsLastSibling();
        }

        void PositionHud()
        {
            float u = UnitsPerMetre;
            if (layout.forestHud)
            {
                // Measured in board widths from Level_4's handle centre, in its
                // authored viewing frame. The panels stay attached to the board.
                hud.SetPositionAndRotation(baseBounds.center,boardView);
                hud.localScale=Vector3.one*(sceneSpan/1000f);
                var ui=layout.forestHud;
                PlacePanel(ui.bar, new Vector3(-.0269f,.7196f,.0143f),.5879f);
                PlacePanel(ui.preview,new Vector3(-.1035f,.4892f,-.2809f),.2406f);
                if(ui.settings.activeSelf)
                {
                    var rect=(RectTransform)ui.settings.transform;
                    if(modal!=rect)
                    {
                        modal=rect;
                        var forward=Flat(focus-head.transform.position);
                        modalPosition=head.transform.position+forward*.67f*u-Vector3.up*.055f*u;
                    }
                    rect.SetPositionAndRotation(modalPosition,Quaternion.LookRotation(modalPosition-head.transform.position,Vector3.up));
                    rect.localScale=Vector3.one*(.42f*u/(rect.rect.width*hud.lossyScale.x));
                }
                else modal=null;
                if(defensePanel && defensePanel.Selected)
                {
                    var r=(RectTransform)defensePanel.transform;
                    var pos=selectedBody?selectedBody.bounds:defensePanel.Selected.touch.bounds;
                    // Keep the transaction in front of the wave preview even for
                    // towers at the back of a tall board, without covering the pet.
                    var anchor=pos.center+Vector3.up*(pos.extents.y+.065f*u);
                    r.position=Vector3.MoveTowards(anchor,head.transform.position,
                        Mathf.Max(.14f*u,Vector3.Distance(anchor,head.transform.position)-.52f*u));
                    r.rotation=Quaternion.LookRotation(r.position-head.transform.position,Vector3.up);
                    r.localScale=Vector3.one*(.16f*u/(r.rect.width*hud.lossyScale.x));
                }
                // Match the reference result behaviour: above the model, facing the player.
                if(layout.settlement.activeSelf)
                {
                    var result=ui.victory.activeSelf?ui.victory:ui.defeat;
                    var rect=(RectTransform)result.transform;
                    rect.localScale=Vector3.one*(.42f*u/(rect.rect.width*hud.lossyScale.x));
                    var above=focus;
                    above.y=2*focus.y-baseBounds.center.y+.055f*u+rect.rect.height*rect.lossyScale.y*.5f;
                    rect.SetPositionAndRotation(above,Quaternion.LookRotation(above-head.transform.position,Vector3.up));
                }
                return;
            }
            // Keep the HUD just above the board, facing the wearer; nothing covers the bridges.
            var top = Mathf.Max(layout.entrance.position.y, layout.exit.position.y);
            hud.position = new Vector3(focus.x, top + .14f*u, focus.z);
            hud.rotation = Quaternion.LookRotation((hud.position-head.transform.position).normalized,Vector3.up);
            hud.localScale = Vector3.one * (.68f*u / 540f);
        }

        void PlacePanel(GameObject panel,Vector3 offset,float relativeWidth)
        {
            var rect=(RectTransform)panel.transform;
            rect.localPosition=offset*1000f;
            var direction=rect.position-head.transform.position;
            rect.rotation=direction.sqrMagnitude>.0001f
                ? Quaternion.LookRotation(direction,Vector3.up)
                : head.transform.rotation;
            rect.localScale=Vector3.one*(1000f*relativeWidth/rect.rect.width);
        }

        public bool Pick(Ray ray,float limit,out RaycastHit hit)
        {
            hit=default;
            foreach(var t in targets)
                if(t && t.GetComponent<Collider>().Raycast(ray,out var candidate,limit))
                { hit=candidate;limit=candidate.distance; }
            return hit.collider!=null;
        }

        public ChapterTwoDefense PickDefense(Ray ray,float limit,out RaycastHit hit)
        {
            hit=default;ChapterTwoDefense tower=null;
            foreach(var d in defenders)
                if(d.Hit(ray,limit,out var h)){tower=d;hit=h;limit=h.distance;}
            return tower;
        }
        Collider selectedBody;
        public void SelectDefense(ChapterTwoDefense tower,Collider body)
        {
            selectedBody=body;tower.outline.outlineUnitsPerMetre=UnitsPerMetre;defensePanel.Open(tower);
        }

        public void Input(NearFarInteractor interactor, bool controller)
        {
            if (!controller && !inputs.ContainsKey(interactor))
            {
                var reader = new PinchInput { source = interactor, previous = interactor.uiPressInput.bypass };
                inputs.Add(interactor, reader);
                interactor.uiPressInput.bypass = reader;
            }
            var input = controller ? interactor.uiPressInput : interactor.selectInput;
            var caster = interactor.farInteractionCaster as InteractionCasterBase;
            var aim = caster && caster.effectiveCastOrigin ? caster.effectiveCastOrigin :
                ((IXRRayProvider)interactor).GetOrCreateRayOrigin();
            if(!controller && !HandAim(interactor,caster,ref aim))
            {CancelHand(interactor);return;}
            var anchor = interactor.transform.parent.Find("Pinch Point Stabilized");
            if (!anchor) anchor = aim;
            rayAnchors[interactor]=anchor;
            var ray = new Ray(aim.position, aim.forward);
            bool overUI = interactor.TryGetCurrentUIRaycastResult(out var ui) && ui.isValid;
            var button=overUI ? ui.gameObject.GetComponentInParent<Selectable>() : null;
            overUI=button && button.IsActive() && button.IsInteractable();
            bool held=input.ReadIsPerformed();
            if(!held)waitRelease.Remove(interactor);
            if(!controller)inputs[interactor].blocked=waitRelease.Contains(interactor);
            float end=ProcessRay(anchor,ray,overUI?Vector3.Distance(ui.worldPosition,ray.origin):float.PositiveInfinity,
                held&&!waitRelease.Contains(interactor),input.ReadWasPerformedThisFrame()&&!waitRelease.Contains(interactor));
            DrawRay(interactor,ray,end);
        }

        bool HandAim(NearFarInteractor interactor,InteractionCasterBase caster,ref Transform aim)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            bool left=interactor.handedness==InteractorHandedness.Left;
            var usage=left?CommonUsages.LeftHand:CommonUsages.RightHand;
            foreach(var device in InputSystem.devices)
            {
                if(!(device is HandInteractionProfile.HandInteraction hand) || !hand.usages.Contains(usage) || !hand.added)continue;
                var pose=hand.pointer.ReadValue();
                if(!pose.isTracked || (pose.trackingState & (UnityEngine.XR.InputTrackingState.Position|UnityEngine.XR.InputTrackingState.Rotation))!=(UnityEngine.XR.InputTrackingState.Position|UnityEngine.XR.InputTrackingState.Rotation)) continue;
                var reader=inputs[interactor];
                if(!reader.pose)
                {
                    reader.pose=new GameObject("Tracked hand aim").transform;
                    reader.pose.SetParent(head.transform.parent,false);
                    if(caster){reader.caster=caster;reader.original=caster.castOrigin;reader.stabilized=caster.enableStabilization;}
                }
                reader.pose.SetLocalPositionAndRotation(pose.position,pose.rotation);
                if(caster){caster.castOrigin=reader.pose;caster.enableStabilization=false;}
                aim=reader.pose;return true;
            }
            // If native aim previously drove this hand, never fall back to the frozen pose.
            if(inputs[interactor].pose)return false;
            handSystems.Clear();SubsystemManager.GetSubsystems(handSystems);
            foreach(var system in handSystems)
                if(system.running && (left?system.leftHand.isTracked:system.rightHand.isTracked))return aim && aim.gameObject.activeInHierarchy;
            return false;
#else
            return aim && aim.gameObject.activeInHierarchy;
#endif
        }

        void CancelHand(NearFarInteractor interactor)
        {
            waitRelease.Add(interactor);
            if(inputs.TryGetValue(interactor,out var reader))reader.blocked=true;
            if(rays.TryGetValue(interactor,out var line)&&line)line.enabled=false;
            if(!rayAnchors.TryGetValue(interactor,out var anchor))return;
            if(bridgeHand==anchor)bridgeHand=null;
            Release(anchor);
        }

        float ProcessRay(Transform anchor,Ray ray,float uiDistance,bool held,bool pressed)
        {
            bool onDeck=Resolve(ray,uiDistance,out var overUI,out var end,out var hit,out var tower,out var animal);
            bool switchHit=hit.collider!=null && !tower;
            if(!overUI && tower && !bridgeHand && !first && Time.timeScale>0 && !layout.settlement.activeSelf)
            {
                tower.outline.outlineUnitsPerMetre=UnitsPerMetre;tower.outline.Hover(true);
                if(pressed)SelectDefense(tower,animal.collider);
                return end;
            }
            if(BridgeGesture(anchor,ray,held,pressed && !overUI &&
                !first && !layout.settlement.activeSelf && Time.timeScale>0 && switchHit,hit))return end;
            if (!held) { Release(anchor); return end; }
            if (!pressed || layout.settlement.activeSelf || Time.timeScale<=0 || overUI) return end;
            if (first && !second && first != anchor) { second = anchor; Rebase(); return end; }
            if(bridgeHand || switchHit)return end;
            if (!first && onDeck) { first = anchor; Rebase(); }
            return end;
        }

        bool Resolve(Ray ray,float uiDistance,out bool overUI,out float end,out RaycastHit bridge,out ChapterTwoDefense tower,out RaycastHit animal)
        {
            end=3f*UnitsPerMetre;
            bool ground=false;
            foreach(var layer in groundLayers)
                if(layer.IntersectRay(ray,out float d) && d>=0 && d<=end){end=d;ground=true;}
            bool switchHit=Pick(ray,end,out bridge);
            if(switchHit)end=bridge.distance;
            tower=PickDefense(ray,end,out animal);
            if(tower)end=animal.distance;
            overUI=uiDistance<=end;
            if(overUI)end=uiDistance;
            if(switchHit && !tower && !overUI && !first && !layout.settlement.activeSelf && Time.timeScale>0)
            {
                var outline=layout.mechanisms[bridge.collider.GetComponent<ChapterTwoTouch>().index].outline;
                if(outline){outline.outlineUnitsPerMetre=UnitsPerMetre;outline.Hover(true);}
            }
            GroundHover(ground,overUI,switchHit || tower!=null);
            return ground && !overUI && !switchHit && !tower;
        }

#if UNITY_EDITOR || UNITY_STANDALONE
        public void MouseAim(Ray ray,float uiDistance,bool pressed)
        {
            Resolve(ray,uiDistance,out bool overUI,out _,out var bridge,out var tower,out var animal);
            if(overUI || !pressed)return;
            if(tower)SelectDefense(tower,animal.collider);
            else if(bridge.collider)layout.Toggle(bridge.collider.GetComponent<ChapterTwoTouch>().index);
        }
#endif

        void GroundHover(bool onDeck,bool overUI,bool overModel)
        {
            if(onDeck && !overUI && !overModel && !bridgeHand && !layout.settlement.activeSelf && Time.timeScale>0)
                groundFeedback.Hover();
        }

        bool BridgeGesture(Transform anchor,Ray ray,bool held,bool began,RaycastHit hit)
        {
            if(bridgeHand==anchor)
            {
                if(!held)
                {
                    if(!dragCommitted)layout.Toggle(bridgeIndex);
                    bridgeHand=null;
                }
                else if(!dragCommitted && Vector3.Distance(ray.GetPoint(grabDistance),grabPoint)>.014f*UnitsPerMetre)
                {
                    layout.Toggle(bridgeIndex);dragCommitted=true;
                }
                return true;
            }
            if (held && began && !bridgeHand)
            {
                bridgeHand=anchor;bridgeIndex=hit.collider.GetComponent<ChapterTwoTouch>().index;
                grabDistance=hit.distance;grabPoint=hit.point;dragCommitted=false;return true;
            }
            return false;
        }

        void DrawRay(NearFarInteractor interactor, Ray ray, float end)
        {
            if (!rays.TryGetValue(interactor,out var line))
            {
                foreach (var curve in interactor.GetComponentsInChildren<CurveVisualController>(true)) curve.enabled = false;
                foreach (var old in interactor.GetComponentsInChildren<LineRenderer>(true)) old.enabled = false;
                var go = new GameObject("Tabletop aim");
                go.transform.SetParent(interactor.transform,false);
                line = go.AddComponent<LineRenderer>();
                if (!VRPointerInput.ApplyVstHandRayMaterial(line))
                {
                    if (!rayMaterial) rayMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                    line.sharedMaterial = rayMaterial;
                }
                line.positionCount = 2;
                line.startColor = line.endColor = new Color(.8f,1f,1f,1f);
                rays.Add(interactor,line);
            }
            line.widthMultiplier = .002f*UnitsPerMetre;
            line.enabled=true;
            line.SetPosition(0,ray.origin);
            line.SetPosition(1,ray.GetPoint(end));
        }
        void Release(Transform anchor)
        {
            if(anchor != first && anchor != second) return;
            if(anchor == first) first = second;
            second = null;
            Rebase();
        }
        void Rebase()
        {
            if(!first) return;
            firstLocal = rig.InverseTransformPoint(first.position);
            if (!second) return;
            direction = Vector3.ProjectOnPlane(rig.InverseTransformPoint(second.position)-firstLocal, Vector3.up);
            pivotLocal = rig.InverseTransformPoint(baseBounds.center);
            startRatio = ratio; startRotation = rig.rotation;
        }

        void LateUpdate()
        {
            if (!rig) return;
            foreach(var pair in rayAnchors)
                if(!pair.Key || !pair.Key.isActiveAndEnabled)CancelHand(pair.Key);
            if(bridgeHand && (!bridgeHand.gameObject.activeInHierarchy || Time.timeScale<=0 || layout.settlement.activeSelf))bridgeHand=null;
            if (first && (!first.gameObject.activeInHierarchy || layout.settlement.activeSelf)) Release(first);
            if (second && !second.gameObject.activeInHierarchy) Release(second);
            if (first && !second)
            {
                var current = rig.InverseTransformPoint(first.position);
                rig.position -= rig.TransformVector(current-firstLocal);
                firstLocal = current;
            }
            else if (first && second)
            {
                var delta = Vector3.ProjectOnPlane(rig.InverseTransformVector(second.position-first.position),Vector3.up);
                if (delta.magnitude < .08f || direction.magnitude < .08f) Rebase();
                else
                {
                    ratio = Mathf.Clamp(startRatio*delta.magnitude/direction.magnitude,.5f,1f);
                    rig.rotation = startRotation * Quaternion.AngleAxis(-Vector3.SignedAngle(direction,delta,Vector3.up),Vector3.up);
                    rig.localScale = Vector3.one * UnitsPerMetre;
                    rig.position += baseBounds.center-rig.TransformPoint(pivotLocal);
                }
            }
            groundFeedback.WidthScale=UnitsPerMetre;
            if(first && !layout.settlement.activeSelf && Time.timeScale>0)groundFeedback.Hover();
            PositionHud();
        }

        public void Restore()
        {
            if (!rig) return;
            if(groundFeedback)Destroy(groundFeedback.gameObject);
            foreach (var pair in inputs)
            {
                if(pair.Key && ReferenceEquals(pair.Key.uiPressInput.bypass,pair.Value))
                    pair.Key.uiPressInput.bypass=pair.Value.previous;
                var p=pair.Value;
                if(p.caster && p.caster.castOrigin==p.pose){p.caster.castOrigin=p.original;p.caster.enableStabilization=p.stabilized;}
                if(p.pose)Destroy(p.pose.gameObject);
            }
            inputs.Clear();
            foreach (var pair in rays)
                if(pair.Value) Destroy(pair.Value.gameObject);
            rays.Clear();
            if(rayMaterial) Destroy(rayMaterial);
            rig.SetPositionAndRotation(initialPosition, initialRotation);
            rig.localScale = initialScale;
            if(head) { head.nearClipPlane=initialNear; head.farClipPlane=initialFar; }
            rig = null;
        }
        void OnDestroy() => Restore();
    }
}
