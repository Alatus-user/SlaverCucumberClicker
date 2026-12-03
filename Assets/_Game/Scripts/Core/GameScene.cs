using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CucumberClicker
{
    /// <summary>
    /// Runs startup code once the game scene (the one with the GameManager) has loaded.
    /// The game now starts in the Loading scene, so [RuntimeInitializeOnLoadMethod(AfterSceneLoad)]
    /// hooks fire there, before the GameManager exists. Those hooks hand their work to
    /// <see cref="WhenLoaded"/>, which runs it right away if the game is already loaded
    /// (pressing Play in Main.unity), or as soon as Main finishes loading.
    /// </summary>
    public static class GameScene
    {
        private static readonly List<Action> pending = new List<Action>();
        private static bool subscribed;

        public static void WhenLoaded(Action create)
        {
            if (GameManager.Instance != null)
            {
                create();
                return;
            }

            pending.Add(create);
            if (subscribed) return;
            SceneManager.sceneLoaded += OnSceneLoaded;
            subscribed = true;
        }

        // sceneLoaded fires after the scene's Awake/OnEnable and before Start, the same moment
        // AfterSceneLoad hooks run, so the hooks behave exactly as before.
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (GameManager.Instance == null) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            subscribed = false;

            Action[] toRun = pending.ToArray();
            pending.Clear();
            foreach (Action create in toRun)
            {
                try { create(); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }

        // Play mode without a domain reload keeps statics: start clean every time.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            if (subscribed) SceneManager.sceneLoaded -= OnSceneLoaded;
            subscribed = false;
            pending.Clear();
        }
    }
}
