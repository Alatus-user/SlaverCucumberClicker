using System;
using System.Collections.Generic;
using UnityEngine;
#if UGS_ANALYTICS
using Unity.Services.Analytics;
using Unity.Services.Core;
#endif

namespace CucumberClicker
{
    /// <summary>
    /// Sends player stats to Unity Analytics (com.unity.services.analytics). Created at runtime,
    /// so no scene rebuild is needed. Two custom events; each must exist in the Unity Cloud
    /// dashboard (Analytics ▸ Event Manager) with the same parameter names, or it is dropped:
    ///
    ///   sessionSummary  – one per session.
    ///       sessionSeconds (float), sessionTaps (int), tapsPerMinute (int, rounded),
    ///       totalPlayTimeSeconds (float), rebirthLevel (int)
    ///   rebirthCompleted – sent on each rebirth.
    ///       rebirthLevel (int), runMinutes (float), totalPlayTimeSeconds (float)
    ///
    /// A "session" is one stretch in the foreground: app start or resume until pause or quit.
    /// On quit (and when the OS kills the app) Unity Services may already be shut down, so the
    /// open session is checkpointed to PlayerPrefs every few seconds, and any session that
    /// couldn't be sent is sent on the next launch.
    /// </summary>
    public class GameAnalytics : MonoBehaviour
    {
        public static GameAnalytics Instance { get; private set; }

        /// <summary>Sessions shorter than this (an accidental open) are not sent.</summary>
        private const float MinSessionSeconds = 3f;
        private const float CheckpointSeconds = 5f;
        private const int MaxUnsent = 20;
        private const string OpenKey = "analytics_open_session";
        private const string UnsentKey = "analytics_unsent_sessions";

        [Serializable]
        private class SessionRecord
        {
            public double seconds;
            public long taps;
            public double totalPlayTimeSeconds;
            public int rebirthLevel;
        }

        [Serializable]
        private class SessionList
        {
            public List<SessionRecord> items = new List<SessionRecord>();
        }

        private float sessionStartRealtime;
        private long sessionStartTaps;
        private bool sessionOpen;
        private float checkpointTimer;
        private bool ready; // Unity Services started and data collection is on.
        private SessionList unsent = new SessionList();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Register() => GameScene.WhenLoaded(CreateInGame);

        private static void CreateInGame()
        {
            if (GameManager.Instance == null || Instance != null) return;
            Instance = new GameObject(nameof(GameAnalytics)).AddComponent<GameAnalytics>();
            DontDestroyOnLoad(Instance.gameObject);
        }

        private async void Start()
        {
            LoadLeftoversFromLastRun();
            BeginSession();
            GameManager game = GameManager.Instance;
            if (game != null) game.Rebirth.Reborn += OnReborn;

#if UGS_ANALYTICS
            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized)
                    await UnityServices.InitializeAsync();
                if (this == null) return;
                // TODO: if you ship in GDPR/PIPL regions, ask for consent first and only call this after "yes".
                AnalyticsService.Instance.StartDataCollection();
                ready = true;
                Debug.Log("[Analytics] Data collection started.");
                SendUnsent(flush: false); // The SDK is already uploading its startup batch.
            }
            catch (Exception e)
            {
                // No network or the project isn't linked to Unity Cloud: the game runs without analytics.
                Debug.LogWarning($"[Analytics] Unity Services init failed: {e.Message}");
            }
#else
            await System.Threading.Tasks.Task.CompletedTask;
#endif
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null) GameManager.Instance.Rebirth.Reborn -= OnReborn;
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!sessionOpen) return;
            checkpointTimer += Time.unscaledDeltaTime;
            if (checkpointTimer < CheckpointSeconds) return;
            checkpointTimer = 0;

            // If the app is killed or quits before EndSession can send, this is what's sent next launch.
            SessionRecord open = CurrentSession();
            if (open != null) PlayerPrefs.SetString(OpenKey, JsonUtility.ToJson(open));
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) EndSession();
            else BeginSession();
        }

        private void OnApplicationQuit() => EndSession();

        /// <summary>Sessions from the last run that never got sent (quit, crash, no network).</summary>
        private void LoadLeftoversFromLastRun()
        {
            try
            {
                string saved = PlayerPrefs.GetString(UnsentKey, "");
                if (!string.IsNullOrEmpty(saved)) unsent = JsonUtility.FromJson<SessionList>(saved) ?? new SessionList();

                string open = PlayerPrefs.GetString(OpenKey, "");
                if (!string.IsNullOrEmpty(open))
                {
                    SessionRecord record = JsonUtility.FromJson<SessionRecord>(open);
                    if (record != null && record.seconds >= MinSessionSeconds) unsent.items.Add(record);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Analytics] Could not read unsent sessions: {e.Message}");
                unsent = new SessionList();
            }

            PlayerPrefs.DeleteKey(OpenKey);
            StoreUnsent();
        }

        private void BeginSession()
        {
            GameManager game = GameManager.Instance;
            if (game == null) return;
            sessionStartRealtime = Time.realtimeSinceStartup;
            sessionStartTaps = game.State.stats.totalTaps;
            checkpointTimer = 0;
            sessionOpen = true;
        }

        /// <summary>The open session so far, or null if it's too short to count.</summary>
        private SessionRecord CurrentSession()
        {
            GameManager game = GameManager.Instance;
            if (game == null) return null;
            float seconds = Time.realtimeSinceStartup - sessionStartRealtime;
            if (seconds < MinSessionSeconds) return null;

            return new SessionRecord
            {
                seconds = seconds,
                // Reset Progress zeroes totalTaps mid-session; never report negative taps.
                taps = Math.Max(0, game.State.stats.totalTaps - sessionStartTaps),
                totalPlayTimeSeconds = game.State.stats.totalPlayTimeSeconds,
                rebirthLevel = game.State.rebirthLevel,
            };
        }

        private void EndSession()
        {
            if (!sessionOpen) return;
            sessionOpen = false;

            SessionRecord record = CurrentSession();
            PlayerPrefs.DeleteKey(OpenKey);
            if (record != null)
            {
                unsent.items.Add(record);
                SendUnsent(flush: true); // On quit this usually fails; the record then waits for the next launch.
            }
            StoreUnsent();
        }

        /// <summary>Sends queued sessions in order; stops at the first failure and keeps the rest.</summary>
        private void SendUnsent(bool flush)
        {
            if (!ready || unsent.items.Count == 0) return;
            int sent = 0;
            foreach (SessionRecord record in unsent.items)
            {
                if (!SendSession(record)) break;
                sent++;
            }

            if (sent == 0) return;
            unsent.items.RemoveRange(0, sent);
            StoreUnsent();
            if (flush) Flush(); // The OS may kill the app while it's in the background.
        }

        private void StoreUnsent()
        {
            // Don't let a device that's always offline grow this forever.
            if (unsent.items.Count > MaxUnsent) unsent.items.RemoveRange(0, unsent.items.Count - MaxUnsent);
            if (unsent.items.Count == 0) PlayerPrefs.DeleteKey(UnsentKey);
            else PlayerPrefs.SetString(UnsentKey, JsonUtility.ToJson(unsent));
            PlayerPrefs.Save();
        }

        private bool SendSession(SessionRecord r)
        {
            double tapsPerMinute = r.seconds > 0 ? r.taps / (r.seconds / 60.0) : 0;
            return Send("sessionSummary", e =>
            {
                e.Add("sessionSeconds", r.seconds);
                e.Add("sessionTaps", r.taps);
                e.Add("tapsPerMinute", (long)Math.Round(tapsPerMinute)); // int in the dashboard schema
                e.Add("totalPlayTimeSeconds", r.totalPlayTimeSeconds);
                e.Add("rebirthLevel", (long)r.rebirthLevel);
            });
        }

        private void OnReborn(int newLevel)
        {
            GameManager game = GameManager.Instance;
            if (game == null) return;
            double runMinutes = game.Rebirth.LastRunPlaySeconds / 60.0;

            if (Send("rebirthCompleted", e =>
                {
                    e.Add("rebirthLevel", (long)newLevel);
                    e.Add("runMinutes", runMinutes);
                    e.Add("totalPlayTimeSeconds", game.State.stats.totalPlayTimeSeconds);
                }))
                Flush();
        }

#if UGS_ANALYTICS
        private bool Send(string eventName, Action<CustomEvent> fill)
        {
            if (!ready) return false;
            try
            {
                var e = new CustomEvent(eventName);
                fill(e);
                AnalyticsService.Instance.RecordEvent(e);
                if (Debug.isDebugBuild) Debug.Log($"[Analytics] Sent {eventName}");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Analytics] {eventName} not sent now ({ex.Message}); will retry next launch if it's a session.");
                return false;
            }
        }

        private static void Flush()
        {
            try
            {
                AnalyticsService.Instance.Flush();
            }
            catch (Exception)
            {
                // The event is recorded; the SDK uploads it on its own schedule.
            }
        }
#else
        private sealed class CustomEvent
        {
            public void Add(string key, object value) { }
        }

        private bool Send(string eventName, Action<CustomEvent> fill) => false;
        private static void Flush() { }
#endif
    }
}
