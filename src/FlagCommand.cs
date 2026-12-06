using System;
using System.Linq;
using UnityEngine;

namespace NewGameMode
{
    public static class FlagCommand
    {
        static float leftStarted = -1f;
        static bool active;
        public static bool Active { get { return active; } }
        public static void Clear() { leftStarted = -1f; active = false; }
        public static void Pump()
        {
            if (!DayLoop.Active || GameManager.currentGameManager == null) { Clear(); return; }
            if (Input.GetMouseButtonDown(0) && active) { active = false; leftStarted = -1f; return; }
            if (!active && Input.GetMouseButton(0))
            {
                if (leftStarted < 0f) { leftStarted = Time.unscaledTime; S1Flow.Trigger("flag.hold_start", "holdSeconds=0"); }
                if (Time.unscaledTime - leftStarted >= 3f) { active = true; leftStarted = -1f; S1Flow.Trigger("flag.ready", "holdSeconds=3 icon=empty"); }
            }
            else if (!Input.GetMouseButton(0)) leftStarted = -1f;
            if (active && Input.GetMouseButtonDown(1)) Execute(Input.mousePosition);
        }
        static void Execute(Vector3 screen)
        {
            try
            {
                CreatureUnit creature = UnityEngine.Object.FindObjectsOfType<CreatureUnit>().Where(c => c != null && c.model != null && c.model.IsEscaped()).OrderBy(c => ScreenDistance(c.transform.position, screen)).FirstOrDefault();
                if (creature != null && ScreenDistance(creature.transform.position, screen) < 90f)
                {
                    int ok = 0, failed = 0;
                    foreach (var agent in AgentManager.instance.GetAgentList().Where(a => a != null && !a.IsDead()))
                    {
                        try { agent.Suppress(creature.model, true); ok++; }
                        catch (Exception ex)
                        {
                            failed++;
                            Harmony_Patch.LogError("[LobotomyRougeLike] flag.suppress failed agent=" + agent.instanceId + " target=" + creature.model.instanceId + " " + ex);
                        }
                    }
                    S1Flow.Trigger("flag.suppress", "target=" + creature.model.instanceId + " employees=all ok=" + ok + " failed=" + failed); active = false; return;
                }
                IsolateRoom room = UnityEngine.Object.FindObjectsOfType<IsolateRoom>().OrderBy(r => ScreenDistance(r.transform.position, screen)).FirstOrDefault();
                if (room == null || room.TargetUnit == null || room.TargetUnit.model == null || ScreenDistance(room.transform.position, screen) >= 120f) return;
                var sefira = room.TargetUnit.model.sefira;
                if (sefira == null) return;
                var movable = MapGraph.instance == null ? null : MapGraph.instance.GetSefiraMovableNodeByRandom(sefira.indexString);
                var node = movable == null ? null : movable.GetCurrentNode();
                if (node == null)
                {
                    Harmony_Patch.LogError("[LobotomyRougeLike] flag.move rejected: no movable node sefira=" + sefira.indexString);
                    S1Flow.Trigger("flag.move.rejected", "sefira=" + sefira.indexString + " reason=no-node"); active = false; return;
                }
                int moved = 0, moveFailed = 0;
                foreach (var agent in AgentManager.instance.GetAgentList().Where(a => a != null && !a.IsDead()))
                {
                    try { agent.MoveToNode(node); moved++; }
                    catch (Exception ex)
                    {
                        moveFailed++;
                        Harmony_Patch.LogError("[LobotomyRougeLike] flag.move failed agent=" + agent.instanceId + " sefira=" + sefira.indexString + " " + ex);
                    }
                }
                S1Flow.Trigger("flag.move", "sefira=" + sefira.indexString + " employees=all moved=" + moved + " failed=" + moveFailed); active = false;
            }
            catch (Exception ex)
            {
                active = false;
                Harmony_Patch.LogError("[LobotomyRougeLike] flag command failed " + ex);
                S1Flow.Trigger("flag.error", "reason=execute");
            }
        }
        static float ScreenDistance(Vector3 world, Vector3 screen)
        {
            var camera = Camera.main;
            return camera == null ? float.MaxValue : Vector2.Distance(camera.WorldToScreenPoint(world), screen);
        }
    }
}
