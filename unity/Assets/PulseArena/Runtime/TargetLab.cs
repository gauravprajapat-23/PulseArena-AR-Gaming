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
        MatchReceipt latest, defenseLatest;
        DateTime finishedOn;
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
            InitializeShell();
            TryLoadArt();
        }

        void LoadLatestRound()
        {
            latest = null;
            try
            {
                latest = Results.Latest();
                historyWarning = Results.HasUnreadableResults;
            }
            catch (Exception ex) when (StorageError(ex)) { historyWarning = true; }
        }

        ResultStore Results => store ??= new ResultStore(Path.Combine(Application.persistentDataPath, "target-lab"));
        static bool StorageError(Exception e) => e is IOException || e is InvalidDataException ||
            e is NotSupportedException || e is UnauthorizedAccessException || e is System.Security.SecurityException;

        ResultStore DefenseStore => new ResultStore(Path.Combine(Application.persistentDataPath,
            mode == SoloMode.Guardian ? "guardian" : "defense"));

        void SaveResult()
        {
            // A failed write retried after midnight still belongs to the day of play.
            if (!saveFailed) finishedOn = DateTime.Today;
            try
            {
                if (Defending)
                {
                    DefenseStore.Save(defense.Receipt,finishedOn);
                    defenseLatest = defense.Receipt;
                }
                else
                {
                    Results.Save(round.Receipt,finishedOn);
                    latest = round.Receipt;
                    historyWarning = false;
                }
                saveFailed = false;
                if (shop != null)
                {
                    ads.RecordMatch((Defending ? defense.Receipt : round.Receipt).MatchId);
                    betweenMatches = true;
                }
                RefreshOwnership();
            }
            catch (Exception ex) when (StorageError(ex)) { saveFailed = true; }
        }

        bool Foreground => Application.isFocused && !lostFocus && !pausedApp;

        void BeginScan(int? repeatSeed = null)
        {
            if (!Foreground) return;
            betweenMatches = false;
            if (room.IsTooHot || art == null) return;
            if (Defending)
            {
                if (!runActive || defense.Result != Outcome.Pending)
                {
                    saveFailed = false;
                    defense = new DefenseRound(mode == SoloMode.Guardian,
                        repeatSeed ?? Guid.NewGuid().GetHashCode(), tutorial);
                    defense.SelectGun(primaryGun);
                    sound ??= new DefenseSound(gameObject);
                    runActive = true;
                }
            }
            else if (!runActive || round.Phase == LabPhase.Finished)
            {
                if (!runActive && repeatLast && latest != null) repeatSeed = latest.Seed;
                repeatLast = false;
                var id = Guid.NewGuid();
                pulseGun = primaryGun;
                round.Reset(id.ToString("N"), repeatSeed ?? (id.GetHashCode() & int.MaxValue),
                    LabRound.DefaultClearance);
                saveFailed = false;
                if (runActive) trial.Next();
                else trial.Begin(round, room.ThermalStatus);
                runActive = true;
            }
            screen = ScreenState.Scanning;
            coreUntil = 0;
            paintedContact = -1;
            feedbackUntil = 0;
            pressedId = presentedId = -1;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            room.StartRoom();
        }

        bool ResumingRound => runActive &&
            (Defending ? defense != null && defense.Phase == LabPhase.Paused : round.Phase == LabPhase.Paused);

        void CancelScan()
        {
            if (!ResumingRound) { Leave(); return; }
            PowerDown();
            screen = ScreenState.Paused;
            message = "Recalibration cancelled.";
        }

        void Update()
        {
            RefreshAds();
            if (ads?.Showing == true) return;
            if (settingsFailed)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) settingsFailed = false;
                return;
            }
            if (shell != Shell.None) { UpdateShell(); return; }
            if (panel == MenuPanel.Lan) { UpdateLan(); return; }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (panel == MenuPanel.Modes && modesFromHome) ReturnToHome();
                else if (panel != MenuPanel.None) panel = MenuPanel.None;
                else if (screen == ScreenState.Scanning || screen == ScreenState.Failure) CancelScan();
                else if (screen == ScreenState.Active) Interrupt("manual", "Round paused.");
                else if (screen == ScreenState.Briefing || screen == ScreenState.Results) ReturnToHome();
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
                    if (!Defending && !round.Calibrate(room.ClearanceMetres))
                    {
                        Interrupt("anchor", "Find a wider, flat tabletop.");
                        return;
                    }
                    if (!(Defending ? defense.Start(Now,room.ClearanceMetres) : round.Start(Now)))
                    {
                        Interrupt("gap", "Time tracking was interrupted.");
                        return;
                    }
                    if (!Defending) trial.Write("placed", round, room.ThermalStatus);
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
            if (Defending) { UpdateDefense(); return; }
            double now = Now;
            round.Tick(now);
            trial.Frame(now);
            if (HandleClock()) return;
            art.Present(room.Anchor, round.Offset, (float)(60 - round.SecondsLeft), StillEffects);
            presentedId = round.TargetId;
            locked = AimingAtTarget(room.Camera.pixelRect.center);
            art.Focus(locked);
        }

        bool CheckTracking()
        {
            if (!room.IsTracking || !room.Anchor)
            {
                string cause = room.IsTooHot ? "thermal" : !room.IsRunning ? "camera" :
                    !room.Anchor ? "anchor" : room.MovementDetected ? "movement" : "tracking";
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

        // Raw touch coordinates outside the camera view are UI/letterbox taps,
        // not interactions with a spawned virtual game object.
        bool InGameViewport(Vector2 pixels) => room.Camera && room.Camera.pixelRect.Contains(pixels);

        // Preserve the lock seen on a short Pulse press. The release still has
        // to pass the same target, tracking, cooldown and viewport checks.
        double pressedAt;
        bool pressedLocked;
        void BeginPulse(long id, bool onTarget)
        {
            pressedId = id;
            pressedAt = Now;
            pressedLocked = onTarget;
        }

        bool PressHit(long id) => id >= 0 && pressedId == id && pressedLocked &&
            Now >= pressedAt && Now - pressedAt <= .20;

        bool AimingAtTarget(Vector2 pixels)
        {
            if (!InGameViewport(pixels)) return false;
            // Projection-aware ray in the AR camera's world space, never against physical geometry.
            Ray ray = room.Camera.ScreenPointToRay(pixels);
            return LabRound.Intersects(Point(ray.origin), Point(ray.direction), Point(art.Center),
                panel == MenuPanel.Lan && lan.Shared ? LabRound.Radius : LabRound.OrbitRadius);
        }

        void Fire(Vector2 pixels, long inputId, bool pressHit = false)
        {
            if (screen != ScreenState.Active || inputId < 0 || presentedId != inputId ||
                !InGameViewport(pixels) || !CheckTracking())
                return;
            double now = Now;
            int points = round.Pulse(inputId, pressHit || AimingAtTarget(pixels), now);
            if (HandleClock() || points < 0) return;
            FireVisual(pulseGun);
            feedback = points == 0 ? "Miss" : "+" + points + " points";
            feedbackUntil = now + .48;
            ProfileInput(now,-1);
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
            if (Defending) defense.Pause();
            else round.Pause();
            screen = ScreenState.Paused;
            message = text;
            if (!Defending) trial.Write("pause", round, room.ThermalStatus, reason);
            PowerDown();
        }

        void PowerDown()
        {
            pressedId = presentedId = -1;
            StopLink();
            muzzleUntil = 0;
            gunView.Reset();
            sound?.Stop();
            art?.Hide();
            if (room) room.StopRoom();
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
        }

        void Leave()
        {
            if (runActive && !Defending)
                trial.Write("exit", round, room ? room.ThermalStatus : -1, "exit");
            if (Defending) defense?.Cancel();
            else round.Cancel();
            panel = MenuPanel.None;
            runActive = false;
            screen = art != null ? ScreenState.Briefing : ScreenState.Failure;
            PowerDown();
        }

        void OnApplicationFocus(bool focused)
        {
            lostFocus = !focused;
            RefreshAds();
            if (!focused) SuspendPlay("focus","The game lost focus.");
        }

        void OnApplicationPause(bool paused)
        {
            pausedApp = paused;
            RefreshAds();
            if (paused) SuspendPlay("background","You left the game.");
        }

        void SuspendPlay(string reason,string notice)
        {
            BreakProfile();
            clearSpace = false;
            if (shell == Shell.Practice && practiceHits < 5) practicePaused = true;
            // Cancel a pending setup too. A delayed permission callback cannot
            // reopen the camera after the user has left the safety briefing.
            if (panel == MenuPanel.Lan)
            {
                if (preparingHost != null)
                {
                    CloseLan();
                    page = NetworkPage.Landing;
                    networkHint = "Hosting cancelled. Check Wi-Fi and open the room again.";
                }
                else SuspendLan();
            }
            else Interrupt(reason,notice);
        }

        void OnDisable() { BreakProfile(); CloseSandbox(); CloseLan(); Leave(); }
        void OnDestroy() { CloseSandbox(); gunView.Dispose(); sound?.Dispose(); art?.Dispose(); }
    }
}
