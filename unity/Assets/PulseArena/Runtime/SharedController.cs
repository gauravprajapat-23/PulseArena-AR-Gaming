using System;
using UnityEngine;
using UnityEngine.XR.ARSubsystems;

namespace PulseArena
{
    public sealed partial class TargetLab
    {
        LanMode selectedMode;
        static readonly string[] ModeNames = { "LAN Sprint", "Pulse Duel", "Arena Circuit", "Team Reactor" };
        static readonly string[] ModeRules = {
            "2–4 players · 60s · Separate tables, shared score race.",
            "2 players · 90s · Race to tag virtual gates on a shared marker.",
            "2–4 players · Three 30s rounds · Clear a shared prism sequence.",
            "2–4 players · Defend the shared reactor through five drone waves."
        };
        static readonly string[] Marks = { "O", "F", "R", "O again" };
        int markIndex, scanRevision;
        TrackableId markSurface;
        Vector3 markOrigin, markForward, markRight;
        Vector3 localO, localF, localR;
        readonly Vector3[] localCourse = new Vector3[8];
        SharedFrame frame;
        string markHint;
        double scanBegan, scanDuration;

        void StartScan()
        {
            if (!Foreground) return;
            networkHint = markHint = "";
            markIndex = 0;
            frame = null;
            scanRevision = lan.AlignmentRevision;
            placementRound = lan.Round;
            pulseGun = primaryGun;
            scanBegan = Now;
            scanning = true;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            room.StartRoom(lan.Shared);
        }

        void RestartMarks(string hint)
        {
            markIndex = 0;
            frame = null;
            markHint = hint;
            room.RestartSample();
        }

        void CaptureMark()
        {
            if (!room.MarkerSteady || markIndex >= Marks.Length) return;
            Vector3 point = room.Candidate.position;
            if (markIndex == 0)
            {
                markOrigin = point;
                markSurface = room.CandidateSurface;
                playPosition = Point(room.Camera.transform.position);
            }
            else if (room.CandidateSurface != markSurface)
            {
                RestartMarks("Table changed. Start at O.");
                return;
            }
            else if (markIndex == 1) markForward = point;
            else if (markIndex == 2) markRight = point;
            else
            {
                if (!(Vector3.Distance(markOrigin,point) <= .012f) ||
                    !SharedFrame.TryCreate(Point(point),Point(markForward),Point(markRight),out frame))
                {
                    RestartMarks("Check 12 cm arms and print scale. Retry at O.");
                    return;
                }
                markOrigin = point;
                if (!room.TryPlace()) { RestartMarks("Hold still and retry at O."); return; }
            }
            markHint = "";
            markIndex++;
            if (markIndex < Marks.Length) room.RestartSample(markIndex == 1 || markIndex == 2);
        }

        void DrawMarkerStep()
        {
            bool pending = markIndex == Marks.Length;
            string name = pending ? "Anchor" : Marks[markIndex];
            string hint = pending || !room.HasCandidate ? room.Hint :
                markHint.Length > 0 ? markHint :
                $"Centre on {name} · {(room.MarkerSteady ? "Tap to confirm" : "Hold steady")}";
            Chip(new Rect(14,12,260,50),$"Marker {scanRevision}   /   {Math.Min(markIndex+1,4)} of 4",Mint);
            Chip(new Rect(14,height-78,width-224,64),hint,Color.white);
            if (Button(new Rect(width-201,height-78,187,64),"Mark "+name,true,!pending && room.MarkerSteady))
                CaptureMark();
        }

        // Capture all three points relative to the tracked Unity anchor. Its initial
        // yaw can differ per device. The printed arms define the common axes.
        bool BindMarks()
        {
            var anchor = room.Anchor;
            if (frame == null || !(room.ClearanceMetres >= RoomProvider.SharedClearance) ||
                !(Vector3.Distance(anchor.position,markOrigin) <= .015f)) return false;
            localO = anchor.InverseTransformPoint(markOrigin);
            localF = anchor.InverseTransformPoint(markForward);
            localR = anchor.InverseTransformPoint(markRight);
            // Cache marker-relative slots in anchor space, including the initial
            // world-to-anchor rotation, so small accepted pose refinements carry through.
            for (int i=0;i<localCourse.Length;i++)
            {
                var slot = sprintLayout.Slot(i);
                if (lan.Mode == LanMode.Reactor)
                    slot = new LabPoint(slot.X,slot.Y+.04,slot.Z);
                var world = frame.ToWorld(slot);
                localCourse[i] = anchor.InverseTransformPoint(new Vector3((float)world.X,(float)world.Y,(float)world.Z));
            }
            scanDuration = Now-scanBegan;
            return lan.Align(scanRevision,frame.Quality);
        }

        bool StableMarker()
        {
            var a = room.Anchor;
            return frame != null && frame.Stable(Point(a.TransformPoint(localO)),
                Point(a.TransformPoint(localF)), Point(a.TransformPoint(localR)));
        }

        void MarkerMoved()
        {
            lan.ResetAlignment();
            SuspendLan("Reference changed. Everyone must scan the marker again.");
        }

        void PresentObjective(float elapsed)
        {
            var slot = sprintLayout.Slot(visibleTarget-1);
            if (!lan.Shared)
            {
                art.Present(room.Anchor,slot,elapsed,StillEffects);
                return;
            }
            var a = room.Anchor;
            // All shared seats use the same metric layout, regardless of plane extent.
            var target = a.TransformPoint(localCourse[(visibleTarget-1)%localCourse.Length]);
            var origin = a.TransformPoint(localO);
            var heading = Vector3.ProjectOnPlane(a.TransformPoint(localF)-origin,Vector3.up);
            art.PresentShared(lan.Mode,target,origin,elapsed,StillEffects,lan.Stage,lan.Integrity,heading);
        }

        string MatchSummary()
        {
            if (lan.Mode == LanMode.Reactor)
                return (lan.Won ? "Reactor saved" : "Defense failed") + $" · {lan.Integrity}% integrity · {lan.Blocks} blocked";
            int best = -1, winner = 0;
            for (int i=1;i<=4;i++)
            {
                if (!lan.Occupied(i)) continue;
                int score = lan.Score(i);
                if (score > best) { best = score; winner = i; }
                else if (score == best) winner = 0;
            }
            return winner == 0 ? $"Draw · {best} points" : $"P{winner} wins · {best} points";
        }

        string ModeStatus()
        {
            switch (lan.Mode)
            {
                case LanMode.Reactor: return $"Wave {lan.Stage}/5 · Core {lan.Integrity}%";
                case LanMode.Circuit: return $"Round {lan.Stage}/3 · P{lan.Self}";
                case LanMode.Duel: return $"Gate {lan.Objective} · P{lan.Self}";
                default: return $"P{lan.Self}   /   {lan.Score(lan.Self)} pts";
            }
        }
    }
}
