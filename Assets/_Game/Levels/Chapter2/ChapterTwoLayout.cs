using System;
using System.Collections;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CuteDefense.Chapter2
{
    // The recreated boards use NavMesh. Each exposed position has its own baked
    // mesh, so moving a bridge cannot mutate a shared asset or strand an agent.
    public sealed partial class ChapterTwoLayout : MonoBehaviour
    {
        [Serializable]
        public struct Mechanism
        {
            public int id;
            public string label;
            public string sound;
            public Transform model;
            public TabletopTarget outline;
            public bool rotates;
            public Vector3 initial;
            public Vector3 alternate;
            public Button button;
            public Text buttonText;
            public Unity.AI.Navigation.NavMeshLink landingA, landingB;
            public Transform liftEntry;
        }

        public string levelKey;
        public string objective;
        public NavMeshSurface surface;
        public NavMeshData[] routes;
        public Mechanism[] mechanisms;
        public Transform entrance;
        public Transform exit;
        public LineRenderer routeGuide;
        public Button startButton;
        public Text status;
        public Text hint;
        public GameObject settlement;
        public Text result;
        public Button replay;
        public Button menu;
        public Button back;
        public ChapterTwoForestHud forestHud;

        public int RouteMask { get; private set; }
        bool moving;

        void Start()
        {
            GameEvents.Instance.OnSwitchPath += OnSwitch;
            startButton.onClick.AddListener(() => StatusManager.Current.TrySpawnARound());
            if (!forestHud)
            {
                replay.onClick.AddListener(() => Load(SceneManager.GetActiveScene().name));
                menu.onClick.AddListener(() => Load("START"));
                back.onClick.AddListener(() => Load("START"));
            }
            for (int i = 0; i < mechanisms.Length; i++)
            {
                int id = mechanisms[i].id;
                if (mechanisms[i].button) mechanisms[i].button.onClick.AddListener(() => OnSwitch(id));
            }
            ConfigureLifts();
            UpdateGuide();
        }

        void OnDestroy()
        {
            if (GameEvents.Instance != null)
                GameEvents.Instance.OnSwitchPath -= OnSwitch;
        }

        void Update()
        {
            var game = StatusManager.Current;
            if (game == null) return;
            var phase = game.Phase;
            UpdateLifts(phase);
            bool canPlan = phase == LevelPhase.Preparing && !moving;
            startButton.interactable = canPlan && game.CanStartRound;
            ShowRouteGuide(canPlan && Time.timeScale > 0);
            if (forestHud)
            {
                settlement.SetActive(phase == LevelPhase.Won || phase == LevelPhase.Lost);
                forestHud.Refresh(game);
                return;
            }
            foreach (var control in mechanisms)
                control.button.interactable = canPlan;
            bool ended = phase == LevelPhase.Won || phase == LevelPhase.Lost;
            if (settlement.activeSelf != ended)
            {
                result.text = phase == LevelPhase.Won ? "布局试玩完成" : "防线失守";
                settlement.SetActive(ended);
            }
            var label = $"生命 {LevelStatus.Lives}    金币 {LevelStatus.Money}";
            if (status.text != label) status.text = label;
            var message = moving ? "机关移动中" : phase == LevelPhase.Combat ? "防守中 · 清场后可切换机关" : objective;
            if (hint.text != message) hint.text = message;
        }

        void OnSwitch(int id)
        {
            int index = Array.FindIndex(mechanisms, m => m.id == id);
            if (index < 0) return;
            Toggle(index);
        }

        public void Toggle(int index)
        {
            var game=StatusManager.Current;
            if (moving || !game || Time.timeScale<=0 ||
                (game.Phase!=LevelPhase.Preparing && game.Phase!=LevelPhase.Combat)) return;
            if (DeferForLift(index)) return;
            int next = RouteMask ^ (1 << index);
            if (routes[next] != null) StartCoroutine(ChangeRoute(index, next));
        }

        struct Passenger
        {
            public EnemyBase enemy;
            public int spawn;
            public Transform deck;
            public Vector3 local,landing;
        }

        IEnumerator ChangeRoute(int index, int next)
        {
            moving = true;
            var control = mechanisms[index];
            if(control.outline)control.outline.Selected=true;
            if (!string.IsNullOrEmpty(control.sound)) AudioManager.Instance?.PlaySFX(control.sound);
            int old=RouteMask, changed=old^next;
            var passengers=new List<Passenger>();
            void Pose(float t)
            {
                for(int i=0;i<mechanisms.Length;i++)
                {
                    if((changed&(1<<i))==0)continue;
                    var m=mechanisms[i];
                    float f=(next&(1<<i))!=0?t:1-t;
                    if(m.rotates)m.model.rotation=Quaternion.Slerp(Quaternion.Euler(m.initial),Quaternion.Euler(m.alternate),f);
                    else m.model.localPosition=Vector3.Lerp(m.initial,m.alternate,f);
                }
                foreach(var p in passengers)
                    if(p.deck && p.enemy && p.enemy.isActiveAndEnabled && p.enemy.SpawnVersion==p.spawn)
                        p.enemy.transform.position=p.deck.TransformPoint(p.local);
            }
            void Collect()
            {
                foreach(var e in LevelStatus.EnemyBaseList)
                {
                    if(!e||e.isdead||!e.agent||!e.agent.isActiveAndEnabled||
                       passengers.Exists(p=>p.enemy==e && p.spawn==e.SpawnVersion))continue;
                    var point=e.transform.position;
                    Transform deck=null;
                    for(int i=0;i<mechanisms.Length && !deck;i++)
                    {
                        if((changed&(1<<i))==0)continue;
                        foreach(var c in mechanisms[i].model.GetComponentsInChildren<Collider>())
                            if(c.gameObject.name=="Bridge touch surface" &&
                               Vector3.Distance(c.ClosestPoint(point),point)<Mathf.Max(.32f,e.agent.radius+.18f))
                            {deck=mechanisms[i].model;break;}
                    }
                    passengers.Add(new Passenger{enemy=e,spawn=e.SpawnVersion,deck=deck,local=deck?deck.InverseTransformPoint(point):point});
                    if(deck)e.agent.updatePosition=false;
                }
            }
            Collect();
            const float duration = .55f;
            for (float time = 0f; time < duration; time += Time.deltaTime)
            {
                Pose(Mathf.SmoothStep(0,1,time/duration));
                yield return null;
            }
            Pose(1);Collect(); // Include any enemies spawned during the animation.
            for(int i=0;i<passengers.Count;i++)
            {
                var p=passengers[i];
                if(!p.enemy||p.enemy.SpawnVersion!=p.spawn)continue;
                var a=p.enemy.agent;
                if(!p.deck){p.local=p.enemy.transform.position;passengers[i]=p;}
                if(p.enemy.isActiveAndEnabled && !p.enemy.isdead)a.enabled=false;
                a.updatePosition=true;
            }
            void Install(int mask){
                surface.RemoveData();surface.navMeshData=routes[mask];surface.AddData();
                for(int i=0;i<mechanisms.Length;i++){
                    var m=mechanisms[i];bool alternate=(mask&(1<<i))!=0;
                    if(m.landingA)m.landingA.enabled=!alternate;
                    if(m.landingB)m.landingB.enabled=alternate;
                }
            }
            Install(next);
            var path=new NavMeshPath();
            bool Land()
            {
                for(int i=0;i<passengers.Count;i++)
                {
                    var p=passengers[i];
                    if(!p.enemy||!p.enemy.isActiveAndEnabled||p.enemy.isdead||p.enemy.SpawnVersion!=p.spawn)continue;
                    if(!NavMesh.SamplePosition(p.enemy.transform.position,out var hit,1.25f,NavMesh.AllAreas) ||
                        !NavMesh.CalculatePath(hit.position,exit.position,NavMesh.AllAreas,path)||path.status!=NavMeshPathStatus.PathComplete)return false;
                    p.landing=hit.position;passengers[i]=p;
                }
                return true;
            }
            if(!Land()){Pose(0);Install(old);next=old;}
            foreach(var p in passengers)
            {
                if(!p.enemy||!p.enemy.isActiveAndEnabled||p.enemy.isdead||p.enemy.SpawnVersion!=p.spawn)continue;
                var a=p.enemy.agent;
                var point=next==old?(p.deck?p.deck.TransformPoint(p.local):p.local):p.landing;
                p.enemy.transform.position=point;a.enabled=true;
                if(a.Warp(point))a.SetDestination(exit.position);
            }
            RouteMask = next;
            if (control.buttonText) control.buttonText.text = control.label + ((next & (1 << index)) == 0 ? " · A" : " · B");
            UpdateGuide();
            if(control.outline)control.outline.Selected=false;
            moving = false;
        }

        void UpdateGuide()
        {
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(entrance.position, exit.position, NavMesh.AllAreas, path)
                || path.status != NavMeshPathStatus.PathComplete)
            {
                routeGuide.positionCount = 0;
                ClearExtraGuide();
                return;
            }
            if (DrawLiftGuide(path.corners)) return;
            var positions = path.corners;
            for (int i = 0; i < positions.Length; i++) positions[i] += Vector3.up * .14f;
            routeGuide.positionCount = positions.Length;
            routeGuide.SetPositions(positions);
        }

        static void Load(string scene)
        {
            Time.timeScale = 1;
            SceneManager.LoadScene(scene);
        }
    }
}
