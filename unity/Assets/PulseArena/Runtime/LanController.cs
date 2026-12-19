using System;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using UnityEngine;

namespace PulseArena
{
    // LAN Sprint shares a logical objective. Each phone places its own local AR anchor.
    public sealed partial class TargetLab
    {
        enum NetworkPage { Landing, Host, Join, Room }
        NetworkPage page;
        LanRoom lan;
        LanDiscovery finder;
        string[] addresses = Array.Empty<string>();
        string localIp = "", remoteIp = "", entryCode = "", networkHint = "";
        int addressIndex, foundIndex, visibleTarget, placementRound;
        bool scanning, placed;
        double lastFrame, nextPulse;
        GUIStyle fieldStyle;
        readonly LabRound sprintLayout = new LabRound();

        static bool SocketFailure(Exception e) => e is SocketException || e is NetworkInformationException ||
            e is NotSupportedException || e is NotImplementedException || e is ArgumentException ||
            e is System.Security.SecurityException || e is UnauthorizedAccessException;

        void EnterLan()
        {
            panel = MenuPanel.Lan;
            page = NetworkPage.Landing;
            localIp = remoteIp = entryCode = networkHint = "";
            addressIndex = foundIndex = 0;
            try { addresses = LanDiscovery.LocalAddresses(); }
            catch (Exception e) when (SocketFailure(e)) { addresses = Array.Empty<string>(); }
            if (addresses.Length != 0) localIp = addresses[0];
        }

        void StopFinding()
        {
            finder?.Dispose();
            finder = null;
            foundIndex = 0;
        }

        void FindRooms(bool host)
        {
            StopFinding();
            try
            {
                finder = new LanDiscovery(localIp,host);
                networkHint = host ? "" : "Searching… You can also type the host IP.";
            }
            catch (Exception e) when (SocketFailure(e))
            {
                networkHint = "Discovery unavailable. Use the host IP and code.";
            }
        }

        void OpenRoom(bool host, bool reconnect = false)
        {
            StopFinding();
            TcpLanTransport socket = null;
            try
            {
                networkHint = "";
                if (host)
                {
                    socket = TcpLanTransport.Listen(localIp);
                    lan = LanRoom.Host(socket,LanProtocol.NewCode(),selectedMode);
                }
                else
                {
                    socket = TcpLanTransport.Connect(remoteIp);
                    if (reconnect)
                    {
                        if (!lan.Reconnect(socket)) { networkHint = "Rejoin expired."; return; }
                    }
                    else lan = LanRoom.Join(socket,entryCode);
                }
                socket = null; // The room now owns the transport.
                entryCode = "";
                page = NetworkPage.Room;
                if (host) FindRooms(true);
            }
            catch (Exception e) when (SocketFailure(e))
            {
                networkHint = "Cannot open room. Check local Wi-Fi, address and permissions.";
            }
            finally { socket?.Dispose(); }
        }

        void CloseLan()
        {
            StopFinding();
            lan?.Dispose();
            lan = null;
            entryCode = "";
            networkHint = "";
            if (scanning || placed) PowerDown();
            scanning = placed = false;
            visibleTarget = 0;
            nextPulse = 0;
        }

        void BackLan()
        {
            if (scanning || placed) { SuspendLan(); return; }
            CloseLan();
            remoteIp = "";
            if (page == NetworkPage.Landing) panel = MenuPanel.Modes;
            page = NetworkPage.Landing;
        }

        void SuspendLan(string hint = "Paused. Check the table and place again.")
        {
            if (!scanning && !placed) return;
            if (lan != null && lan.Connected && lan.Phase != LanPhase.Finished) lan.SetPlaced(false);
            scanning = placed = false;
            visibleTarget = 0;
            PowerDown();
            networkHint = hint;
        }

        void UpdateLan()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) { BackLan(); return; }
            long ms = (long)(Now*1000);
            try { finder?.Poll(ms); }
            catch (Exception e) when (SocketFailure(e))
            {
                StopFinding();
                networkHint = "Discovery unavailable. Use the host IP and code.";
            }
            if (lan == null) return;
            try { lan.Poll(ms); }
            catch (Exception e) when (SocketFailure(e))
            {
                CloseLan();
                page = NetworkPage.Landing;
                networkHint = "Local network lost. Check Wi-Fi and reopen the room.";
                return;
            }
            if (finder != null && lan.Phase != LanPhase.Lobby) StopFinding();
            if ((placed || scanning) && (placementRound != lan.Round ||
                (lan.Shared && scanRevision != lan.AlignmentRevision)))
                SuspendLan("Round or marker changed. Place again.");
            if (!lan.Connected || lan.Phase == LanPhase.Finished)
            {
                SuspendLan("");
                return;
            }
            if (scanning)
            {
                if (room.IsStarting) return;
                if (!room.IsRunning) { SuspendLan(room.Hint); return; }
                if (lan.Shared && markIndex > 0 && (!room.IsTracking ||
                    !LabRound.WithinStationaryLimit(playPosition,Point(room.Camera.transform.position))))
                {
                    SuspendLan("Tracking interrupted. Restart at O from one spot.");
                    return;
                }
                if (room.Anchor && room.IsTracking)
                {
                    sprintLayout.Reset("sprint",lan.Round,lan.Shared ? .23 : room.ClearanceMetres);
                    playPosition = Point(room.Camera.transform.position);
                    lastFrame = Now;
                    placementRound = lan.Round;
                    placed = true;
                    scanning = false;
                    art.Hide();
                    networkHint = "";
                    if (lan.Shared)
                    {
                        if (!BindMarks()) SuspendLan("Use a wider stable table. Leave 30 cm clear around O.");
                    }
                    else if (!lan.SetPlaced(true)) SuspendLan();
                }
                else
                {
                    if (lan.Shared && markIndex == Marks.Length && !room.IsPlacing)
                        RestartMarks("Anchor unavailable. Retry at O.");
                    if (room.HasCandidate && room.IsTracking)
                        art.Scan(room.Candidate,lan.Shared ? room.MarkerSteady : room.CanPlace);
                    else art.Hide();
                }
                return;
            }
            if (!placed || !LanTracking()) return;
            lastFrame = Now;
            if (!lan.CanPlay) { art.Hide(); visibleTarget = 0; return; }
            visibleTarget = lan.Objective;
            PresentObjective((lan.RoundDurationMs-lan.RemainingMs)/1000f);
            locked = AimingAtTarget(room.Camera.pixelRect.center);
            if (presentedId > 0 && presentedId != visibleTarget) pressedId = -1;
            presentedId = visibleTarget;
            art.Focus(locked);
        }

        bool LanTracking()
        {
            if (Now-lastFrame > .5 || !room.IsTracking || !room.Anchor ||
                !LabRound.WithinStationaryLimit(playPosition,Point(room.Camera.transform.position)))
            {
                SuspendLan("Tracking interrupted. Stay in one spot and place again.");
                return false;
            }
            if (lan.Shared && !StableMarker())
            {
                MarkerMoved();
                return false;
            }
            return true;
        }

        void SendPulse(Vector2 pixels)
        {
            if (!placed || !lan.CanPlay || Now < nextPulse || visibleTarget != lan.Objective ||
                !LanTracking()) return;
            nextPulse = Now + .4;
            if (AimingAtTarget(pixels)) lan.Hit(visibleTarget);
        }

        void DrawLan()
        {
            if (scanning || (placed && lan.CanPlay && visibleTarget > 0))
            {
                float scale = Mathf.Min(Screen.safeArea.width/604f,Screen.safeArea.height/348f);
                var center = room.Camera ? room.Camera.pixelRect.center : new Vector2(Screen.width/2,Screen.height/2);
                cross = new Vector2((center.x-Screen.safeArea.x)/scale,(Screen.safeArea.yMax-center.y)/scale);
                if (Button(new Rect(width-120,12,106,50),scanning ? "Cancel" : "Pause"))
                { SuspendLan(); return; }
                DrawReticle(!scanning && locked);
                if (scanning)
                {
                    if (lan.Shared) { DrawMarkerStep(); return; }
                    Chip(new Rect(14,height-78,width-224,64),room.Hint,Color.white);
                    if (Button(new Rect(width-201,height-78,187,64),"Place",true,room.CanPlace))
                        room.TryPlace();
                    return;
                }
                Chip(new Rect(14,12,202,50),ModeStatus(),Mint);
                if (lan.Shared && Button(new Rect(width-201,72,187,46),"Marker moved"))
                { MarkerMoved(); return; }
                Chip(new Rect(width/2-68,12,136,50),$"{(lan.RemainingMs+999)/1000}s left",Color.white);
                string scores = "";
                for (int i=1;i<=4;i++)
                    if (lan.Occupied(i)) scores += $"P{i} {lan.Score(i)}{(lan.Ready(i) ? "" : " *")}   ";
                Chip(new Rect(14,height-76,width-201,62),
                    (locked ? "Locked" : lan.Mode == LanMode.Duel ? "Aim at gate" : lan.Mode == LanMode.Reactor ? "Tag drone" : "Aim at prism")+"   /   "+scores,locked ? Gold : Color.white);
                var pulse = new Rect(width-174,height-76,160,62);
                var e = Event.current;
                if (e.type == EventType.MouseDown && e.button == 0)
                {
                    pressedId = pulse.Contains(e.mousePosition) && Now >= nextPulse ? visibleTarget : -1;
                    if (e.mousePosition.y > 66 && e.mousePosition.y < height-82 &&
                        !(lan.Shared && e.mousePosition.x >= width-201 && e.mousePosition.y <= 118))
                    {
                        var p = GUI.matrix.MultiplyPoint3x4(e.mousePosition);
                        SendPulse(new Vector2(p.x,Screen.height-p.y));
                        e.Use();
                    }
                }
                if (Button(pulse,"Pulse",true,Now >= nextPulse) && pressedId == visibleTarget)
                {
                    SendPulse(room.Camera.pixelRect.center);
                    pressedId = -1;
                }
                return;
            }

            Fill(new Rect(-width,-height,width*3,height*3),Navy);
            float x = (width-580)/2, y = (height-336)/2;
            Fill(new Rect(x,y,580,336),Panel);
            if (page == NetworkPage.Room) { RoomMenu(x,y); return; }
            Text(new Rect(x+16,y+10,395,48),"LAN rooms",27,Mint,true,TextAnchor.MiddleLeft);
            if (Button(new Rect(x+444,y+10,120,48),"Back")) { BackLan(); return; }
            if (page == NetworkPage.Landing)
            {
                Text(new Rect(x+16,y+66,548,96),
                    "2–4 players on trusted private Wi-Fi or a hotspot. Use one printed marker for Pulse Duel, Arena Circuit or Team Reactor. LAN Sprint uses separate tables.",17,Soft);
                if (Button(new Rect(x+16,y+172,267,60),"Create room",true)) page = NetworkPage.Host;
                if (Button(new Rect(x+297,y+172,267,60),"Join room")) page = NetworkPage.Join;
                Text(new Rect(x+16,y+242,548,78),networkHint.Length == 0 ?
                    "No Internet service needed. Traffic is local and unencrypted. Share the code in person." : networkHint,
                    16,Gold);
                return;
            }

            bool hosting = page == NetworkPage.Host;
            if (hosting)
            {
                for (int i=0;i<ModeNames.Length;i++)
                    if (Button(new Rect(x+16+138*i,y+61,134,48),ModeNames[i],(int)selectedMode==i))
                        selectedMode = (LanMode)i;
                Text(new Rect(x+16,y+111,548,36),ModeRules[(int)selectedMode],15,Soft);
                localIp = Field(new Rect(x+16,y+149,334,50),localIp,15);
                if (Button(new Rect(x+362,y+149,202,50),"Next interface",false,addresses.Length>1))
                    localIp = addresses[++addressIndex % addresses.Length];
                Text(new Rect(x+16,y+201,548,60),networkHint.Length == 0 ?
                    "Use this phone’s Wi-Fi or hotspot IPv4 address. Opening a room allows nearby discovery." : networkHint,16,Soft);
                if (Button(new Rect(x+16,y+266,548,54),"Open private room",true,ValidIp(localIp))) OpenRoom(true);
                return;
            }

            var found = finder?.Found ?? Array.Empty<string>();
            if (Button(new Rect(x+16,y+66,250,48),finder == null ? "Find nearby" : "Stop search"))
            {
                if (finder != null) { StopFinding(); networkHint = ""; }
                else FindRooms(false);
            }
            if (Button(new Rect(x+278,y+66,286,48),found.Length == 0 ? "No nearby rooms" :
                $"Use {found[foundIndex%found.Length]}  ›",false,found.Length > 0))
            {
                remoteIp = found[foundIndex++%found.Length];
                networkHint = "Host selected. Enter the code shared in person.";
            }
            Text(new Rect(x+16,y+118,330,30),"Host IPv4 address",15,Soft);
            Text(new Rect(x+358,y+118,206,30),"Six-digit code",15,Soft);
            remoteIp = Field(new Rect(x+16,y+150,330,50),remoteIp,15);
            entryCode = Field(new Rect(x+358,y+150,206,50),entryCode,6);
            if (addresses.Length > 1 && Button(new Rect(x+16,y+209,205,48),$"Via {localIp}  ›"))
            {
                localIp = addresses[++addressIndex % addresses.Length];
                if (finder != null) FindRooms(false);
            }
            float inset = addresses.Length > 1 ? 215 : 0;
            Text(new Rect(x+16+inset,y+204,548-inset,56),networkHint.Length == 0 ?
                "Enter an address manually if discovery is blocked." : networkHint,16,Soft);
            if (Button(new Rect(x+16,y+266,548,54),"Connect",true,
                ValidIp(remoteIp) && LanDiscovery.ValidCode(entryCode))) OpenRoom(false);
        }

        static bool ValidIp(string address) => TcpLanTransport.IsLocalAddress(address) &&
            !address.StartsWith("127.",StringComparison.Ordinal);

        string Field(Rect box,string value,int limit)
        {
            if (fieldStyle == null)
            {
                fieldStyle = new GUIStyle(GUI.skin.textField) { fontSize = 20, alignment = TextAnchor.MiddleCenter };
                fieldStyle.normal.textColor = Color.white;
            }
            return GUI.TextField(box,value,limit,fieldStyle);
        }

        void RoomMenu(float x,float y)
        {
            bool host = lan.IsHost, done = lan.Phase == LanPhase.Finished;
            Text(new Rect(x+16,y+6,340,48),done ? "Results · "+ModeNames[(int)lan.Mode] : ModeNames[(int)lan.Mode],23,Mint,true,TextAnchor.MiddleLeft);
            if (Button(new Rect(x+400,y+6,164,48),host ? "End room" : "Leave room"))
            {
                CloseLan();
                page = NetworkPage.Landing;
                return;
            }
            if (!lan.Connected)
            {
                Text(new Rect(x+16,y+75,548,120),lan.Status+"\n"+networkHint,19,Soft);
                if (lan.CanReconnect && Button(new Rect(x+120,y+222,340,54),$"Rejoin · {lan.RetrySeconds}s",true))
                    OpenRoom(false,true);
                return;
            }
            string address = host ? $"{localIp}    /    Code {lan.RoomCode}" :
                $"P{lan.Self}    /    Last update {lan.UpdateAgeMs} ms ago";
            if (lan.Shared) address += $"    /    Ref {lan.AlignmentRevision}";
            Text(new Rect(x+16,y+56,548,32),address,17,Gold,true);
            for (int i=1;i<=4;i++)
            {
                string label = !lan.Occupied(i) ? "Empty" : !lan.Online(i) ? "Offline" :
                    done ? "Finished" : lan.Ready(i) ? "Placed · Ready" : lan.Placed(i) ? "Placed · Waiting" : "Needs placement";
                if (lan.Shared && lan.Placed(i)) label += $" {lan.Quality(i)}%";
                if (lan.Mode == LanMode.Duel && i>2) continue;
                string age = host && i > 1 && lan.Online(i) ? $"    {lan.PeerAgeMs(i)} ms ago" : "";
                string who = $"P{i}" + (i == 1 ? " Host" : "") + (lan.Self == i ? " · You" : "");
                Chip(new Rect(x+16,y+90+29*(i-1),548,27),
                    $"{who}      {label}      {lan.Score(i)} pts{age}",i == lan.Self ? Mint : Soft);
            }
            string tip = done ? MatchSummary() :
                networkHint.Length != 0 ? networkHint :
                lan.Shared && placed && !lan.Ready(lan.Self) ? $"Marker fit {frame.Quality}% in {scanDuration:0.0}s. Confirm the same sheet, then tap Ready." :
                lan.Shared && placed && lan.Frozen ? "Clock paused. Waiting for players to realign and tap Ready." :
                lan.Shared && !placed ? "Use one agreed marker on a clear table. Stay still and aim at O, F, R, then O." :
                placed && !lan.Ready(lan.Self) ? "Tap Ready when you’re comfortable. Pause releases the camera." :
                placed ? "Waiting for ready players. Tap Pause to release the camera." :
                "Stay in one spot in a clear, private space. Scan a table with the camera. Then tap Ready.";
            bool reset = lan.Shared && !done;
            Text(new Rect(x+16,y+207,reset ? 376 : 548,56),tip,16,Soft);
            if (reset && Button(new Rect(x+400,y+210,164,49),"Marker moved"))
            { MarkerMoved(); return; }
            if (done)
            {
                if (host && Button(new Rect(x+16,y+271,548,51),"Rematch",true) && lan.Rematch()) FindRooms(true);
                return;
            }
            if (Button(new Rect(x+16,y+271,306,51),placed ? "Pause" : "I’m 18+ · Scan table",!placed,!room.IsTooHot))
            {
                if (placed) SuspendLan();
                else StartScan();
            }
            var right = new Rect(x+334,y+271,230,51);
            if (room.NeedsSettings && !placed)
            {
                if (Button(right,"Camera settings")) room.OpenSettings();
            }
            else if (placed && !lan.Ready(lan.Self))
            {
                if (Button(right,"Ready",true,lan.Placed(lan.Self)) && LanTracking()) lan.SetReady(true);
            }
            else if (host && lan.Phase == LanPhase.Lobby)
            {
                if (Button(right,lan.Shared ? "Start match" : "Start sprint",true,lan.CanStart && placed) && LanTracking() && lan.Start()) StopFinding();
            }
            else Chip(right,lan.Frozen ? "Waiting for alignment" : lan.Phase == LanPhase.Playing ?
                $"Need 2 ready · {(lan.RemainingMs+999)/1000}s" : "Host starts",Gold);
        }
    }
}
