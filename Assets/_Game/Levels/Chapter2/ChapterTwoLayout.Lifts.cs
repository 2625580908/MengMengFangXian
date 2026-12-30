using System;
using System.Collections;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace CuteDefense.Chapter2
{
    public sealed partial class ChapterTwoLayout
    {
        int[] liftIndices = Array.Empty<int>();
        bool[] liftBusy;
        int deferredSwitch = -1;
        LineRenderer[] extraGuide = Array.Empty<LineRenderer>();

        void ConfigureLifts()
        {
            var indices = new List<int>();
            for (int i = 0; i < mechanisms.Length; i++)
                if (mechanisms[i].liftEntry) indices.Add(i);
            liftIndices = indices.ToArray();
            liftBusy = new bool[mechanisms.Length];
            if (liftIndices.Length == 0) return;
            extraGuide = new LineRenderer[liftIndices.Length];
            for (int i = 0; i < extraGuide.Length; i++)
            {
                var line = Instantiate(routeGuide, routeGuide.transform.parent);
                line.name = "Route after lift";
                line.positionCount = 0;
                extraGuide[i] = line;
            }
        }

        bool DeferForLift(int index)
        {
            foreach (int lift in liftIndices)
                if (liftBusy[lift])
                {
                    deferredSwitch = index;
                    return true;
                }
            return false;
        }

        NavMeshLink SelectedLanding(int lift) =>
            (RouteMask & (1 << lift)) == 0 ? mechanisms[lift].landingA : mechanisms[lift].landingB;

        void UpdateLifts(LevelPhase phase)
        {
            if (liftIndices.Length == 0 || phase is LevelPhase.Won or LevelPhase.Lost) return;
            if (deferredSwitch >= 0 && !moving)
            {
                int index = deferredSwitch;
                deferredSwitch = -1;
                Toggle(index);
                if (moving || deferredSwitch >= 0) return;
            }
            if (moving) return;
            foreach (var enemy in LevelStatus.EnemyBaseList)
            {
                if (!enemy || enemy.isdead || !enemy.agent || !enemy.agent.isOnNavMesh) continue;
                var agent = enemy.agent;
                agent.autoTraverseOffMeshLink = false;
                if (!agent.isOnOffMeshLink) continue;
                var link = agent.currentOffMeshLinkData;
                foreach (int lift in liftIndices)
                {
                    if (link.owner != SelectedLanding(lift)) continue;
                    if (!liftBusy[lift]) StartCoroutine(RideLift(lift, enemy, link.endPos));
                    break;
                }
            }
        }

        IEnumerator RideLift(int index, EnemyBase rider, Vector3 exitPoint)
        {
            var m = mechanisms[index];
            var agent = rider.agent;
            int spawn = rider.SpawnVersion;
            var dock = m.model.localPosition;
            var top = m.model.Find("Flush limestone tread").GetComponent<Renderer>();
            var boardPoint = rider.transform.position;
            var entry = m.model.parent.InverseTransformPoint(m.liftEntry.position);
            bool updateRotation = agent.updateRotation;
            liftBusy[index] = true;
            agent.updatePosition = false;
            agent.updateRotation = false;

            bool Alive() => rider && rider.isActiveAndEnabled && rider.SpawnVersion == spawn &&
                !rider.isdead && agent && agent.isOnNavMesh && agent.isOnOffMeshLink;
            Vector3 DeckPoint()
            {
                var p = m.model.position;
                p.y = top.bounds.max.y + agent.baseOffset;
                return p;
            }
            IEnumerator Move(Vector3 target, bool carry)
            {
                var start = m.model.localPosition;
                float duration = Mathf.Max(.12f,
                    Vector3.Distance(m.model.parent.TransformPoint(start), m.model.parent.TransformPoint(target)) / 5f);
                for (float t = 0; t < duration && Alive(); t += Time.deltaTime)
                {
                    m.model.localPosition = Vector3.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t / duration));
                    if (carry) rider.transform.position = DeckPoint();
                    yield return null;
                }
                m.model.localPosition = target;
                if (carry && Alive()) rider.transform.position = DeckPoint();
            }
            IEnumerator Step(Vector3 target)
            {
                var start = rider.transform.position;
                float duration = Mathf.Max(.12f, Vector3.Distance(start, target) / Mathf.Max(1f, agent.speed));
                var direction = Vector3.ProjectOnPlane(target - start, Vector3.up);
                if (direction.sqrMagnitude > .001f) rider.transform.rotation = Quaternion.LookRotation(direction);
                for (float t = 0; t < duration && Alive(); t += Time.deltaTime)
                {
                    rider.transform.position = Vector3.Lerp(start, target, t / duration);
                    yield return null;
                }
                if (Alive()) rider.transform.position = target;
            }

            yield return Move(entry, false);
            if (Alive())
            {
                rider.transform.position = boardPoint;
                yield return Step(DeckPoint());
            }
            if (Alive()) yield return Move(dock, true);
            if (Alive())
            {
                exitPoint.y = DeckPoint().y;
                yield return Step(exitPoint);
            }
            if (Alive()) agent.CompleteOffMeshLink();
            if (agent)
            {
                agent.updatePosition = true;
                agent.updateRotation = updateRotation;
            }
            m.model.localPosition = dock;
            liftBusy[index] = false;
        }

        void ShowRouteGuide(bool visible)
        {
            routeGuide.enabled = visible;
            foreach (var line in extraGuide) line.enabled = visible;
        }

        void ClearExtraGuide()
        {
            foreach (var line in extraGuide) line.positionCount = 0;
        }

        bool DrawLiftGuide(Vector3[] corners)
        {
            if (extraGuide.Length == 0) return false;
            ClearExtraGuide();
            int segment = 0;
            var points = new List<Vector3>();
            void Flush()
            {
                var line = segment == 0 ? routeGuide : extraGuide[segment - 1];
                line.positionCount = points.Count;
                line.SetPositions(points.ToArray());
                points.Clear();
            }
            Vector3 Raised(Vector3 p) => p + Vector3.up * .14f;
            points.Add(Raised(corners[0]));
            for (int i = 1; i < corners.Length; i++)
            {
                foreach (int index in liftIndices)
                {
                    var landing = SelectedLanding(index);
                    var start = landing.transform.TransformPoint(landing.startPoint);
                    var end = landing.transform.TransformPoint(landing.endPoint);
                    if (Vector3.Distance(start, corners[i-1]) > .24f ||
                        Vector3.Distance(end, corners[i]) > .24f) continue;
                    Flush();
                    segment++;
                    break;
                }
                points.Add(Raised(corners[i]));
            }
            Flush();
            return true;
        }
    }
}
