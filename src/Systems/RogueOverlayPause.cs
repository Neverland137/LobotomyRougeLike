using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;

namespace NewGameMode
{


    public static class RogueOverlayPause
    {
        static int owners;
        static bool pausedByOverlay;
        public static void Enter(string source)
        {
            try
            {
                if (++owners > 1) return;
                var manager = GameManager.currentGameManager;
                if (manager == null || manager.state == GameState.PAUSE) return;
                MissingMemeRuntime.ForcePause = true;
                manager.Pause();
                MissingMemeRuntime.ForcePause = false;
                pausedByOverlay = true;
                S1Flow.Trigger("ui.overlay.pause", "source=" + source + " forced=true");
            }
            catch (Exception ex) { MissingMemeRuntime.ForcePause = false; owners = 0; S1Flow.Fail(ex); }
        }
        public static void Exit(string source)
        {
            try
            {
                if (owners > 0) owners--;
                if (owners != 0 || !pausedByOverlay) return;
                var manager = GameManager.currentGameManager;
                if (manager != null && manager.state == GameState.PAUSE)
                {
                    MissingMemeRuntime.ForcePause = true;
                    manager.Resume();
                    MissingMemeRuntime.ForcePause = false;
                }
                pausedByOverlay = false;
                S1Flow.Trigger("ui.overlay.resume", "source=" + source + " forced=true");
            }
            catch (Exception ex) { MissingMemeRuntime.ForcePause = false; owners = 0; pausedByOverlay = false; S1Flow.Fail(ex); }
        }
    }
}


