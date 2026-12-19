using System;
using System.IO;
using UnityEngine;

namespace PulseArena
{
    [DisallowMultipleComponent]
    public sealed partial class TargetLab : MonoBehaviour
    {
        enum ScreenState { Briefing, Scanning, Active, Paused, Results, Failure }
        readonly LabRound round = new LabRound();
        readonly TrialLog trial = new TrialLog();
        RoomProvider room;
        ArenaArt art;
        ScreenState screen;
        LabPoint playPosition;
        bool reducedMotion, highContrast, locked, runActive;
        ResultStore store;
        MatchReceipt latest;
        bool saveFailed, historyWarning, repeatLast;
        string message, feedback;
        long presentedId = -1;
        double feedbackUntil;
        static double Now => Time.realtimeSinceStartupAsDouble;
        static LabPoint Point(Vector3 p) => new LabPoint(p.x, p.y, p.z);

        void Awake()
        {
            Application.targetFrameRate = 30;
            room = gameObject.AddComponent<RoomProvider>();
            Shader shader = Resources.Load<Shader>("PulsePrism");
            if (!shader || !shader.isSupported)
            {
                message = "Prism rendering is unavailable. Check the graphics settings and shader.";
                screen = ScreenState.Failure;
                return;
            }
            art = new ArenaArt(shader);
            reducedMotion = PlayerPrefs.GetInt("reduceMotion", 0) == 1;
            highContrast = PlayerPrefs.GetInt("highContrast", 0) == 1;
            try
            {
                latest = Results.Latest();
                historyWarning = Results.HasUnreadableResults;
            }
            catch (Exception ex) when (StorageError(ex)) { historyWarning = true; }
        }

        ResultStore Results => store ??= new ResultStore(Path.Combine(Application.persistentDataPath, "target-lab"));
        static bool StorageError(Exception e) => e is IOException || e is InvalidDataException ||
            e is UnauthorizedAccessException || e is System.Security.SecurityException;

        void SaveResult()
        {
            try
            {
                Results.Save(round.Receipt);
                latest = round.Receipt;
                historyWarning = false;
                saveFailed = false;
            }
            catch (Exception ex) when (StorageError(ex)) { saveFailed = true; }
        }

        void BeginScan(int? repeatSeed = null)
        {
            if (room.IsTooHot || art == null) return;
            if (!runActive || round.Phase == LabPhase.Finished)
            {
                if (!runActive && repeatLast && latest != null) repeatSeed = latest.Seed;
                repeatLast = false;
                var id = Guid.NewGuid();
                round.Reset(id.ToString("N"), repeatSeed ?? (id.GetHashCode() & int.MaxValue),
                    LabRound.DefaultClearance);
                saveFailed = false;
                if (runActive) trial.Next();
                else trial.Begin(round, room.ThermalStatus);
                runActive = true;
            }
            screen = ScreenState.Scanning;
            feedbackUntil = 0;
            pressedId = presentedId = -1;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            room.StartRoom();
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (screen == ScreenState.Active) Interrupt("manual", "Round paused.");
                else if (screen == ScreenState.Briefing) Application.Quit();
                else Leave();
                return;
            }
            if (screen == ScreenState.Scanning)
            {
                if (room.IsStarting) return;
                if (!room.IsRunning)
                {
                    message = room.Hint;
                    screen = ScreenState.Failure;
                    PowerDown();
                    return;
                }
                if (room.Anchor && room.IsTracking)
                {
                    playPosition = Point(room.Camera.transform.position);
                    if (!round.Calibrate(room.ClearanceMetres))
                    {
                        Interrupt("anchor", "Find a wider, flat tabletop.");
                        return;
                    }
                    if (!round.Start(Now))
                    {
                        Interrupt("gap", "Time tracking was interrupted.");
                        return;
                    }
                    trial.Write("placed", round, room.ThermalStatus);
                    screen = ScreenState.Active;
                }
                else
                {
                    if (room.HasCandidate && room.IsTracking) art.Scan(room.Candidate, room.CanPlace);
                    else art.Hide();
                    return;
                }
            }
            if (screen != ScreenState.Active || !CheckTracking()) return;
            double now = Now;
            round.Tick(now);
            trial.Frame(now);
            if (HandleClock()) return;
            art.Present(room.Anchor, round.Offset, (float)(60 - round.SecondsLeft), reducedMotion);
            presentedId = round.TargetId;
            locked = AimingAtTarget(room.Camera.pixelRect.center);
            art.Focus(locked);
        }

        bool CheckTracking()
        {
            if (!room.IsTracking || !room.Anchor)
            {
                string cause = room.IsTooHot ? "thermal" : !room.IsRunning ? "camera" :
                    !room.Anchor ? "anchor" : "tracking";
                string hint = room.PauseReason;
                Interrupt(cause, string.IsNullOrEmpty(hint) ? "Alignment lost." : hint);
                return false;
            }
            if (!LabRound.WithinStationaryLimit(playPosition, Point(room.Camera.transform.position)))
            {
                Interrupt("movement", "Your phone moved too far. Stay in one spot.");
                return false;
            }
            return true;
        }

        bool AimingAtTarget(Vector2 pixels)
        {
            // Projection-aware ray in the AR camera's world space, never against physical geometry.
            Ray ray = room.Camera.ScreenPointToRay(pixels);
            return LabRound.Intersects(Point(ray.origin), Point(ray.direction), Point(art.Center));
        }

        void Fire(Vector2 pixels, long inputId)
        {
            if (screen != ScreenState.Active || inputId < 0 || presentedId != inputId || !CheckTracking())
                return;
            double now = Now;
            int points = round.Pulse(inputId, AimingAtTarget(pixels), now);
            if (HandleClock() || points < 0) return;
            feedback = points == 0 ? "Miss" : "+" + points + " points";
            feedbackUntil = now + .48;
            presentedId = -1;
        }

        bool HandleClock()
        {
            if (round.Phase == LabPhase.Paused)
            {
                Interrupt("gap", "Frame tracking was interrupted.");
                return true;
            }
            if (round.Phase != LabPhase.Finished) return false;
            screen = ScreenState.Results;
            trial.Write("round", round, room.ThermalStatus);
            PowerDown();
            SaveResult();
            return true;
        }

        void Interrupt(string reason, string text)
        {
            if (screen != ScreenState.Active && screen != ScreenState.Scanning) return;
            round.Pause();
            screen = ScreenState.Paused;
            message = text;
            trial.Write("pause", round, room.ThermalStatus, reason);
            PowerDown();
        }

        void PowerDown()
        {
            pressedId = presentedId = -1;
            art?.Hide();
            if (room) room.StopRoom();
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
        }

        void Leave()
        {
            if (runActive)
                trial.Write("exit", round, room ? room.ThermalStatus : -1, "exit");
            round.Cancel();
            runActive = false;
            screen = art != null ? ScreenState.Briefing : ScreenState.Failure;
            PowerDown();
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && room && !room.IsStarting)
                Interrupt("focus", "The game lost focus.");
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && room && !room.IsStarting)
                Interrupt("background", "You left the game.");
        }

        void OnDisable() => Leave();
        void OnDestroy() => art?.Dispose();
    }
}
