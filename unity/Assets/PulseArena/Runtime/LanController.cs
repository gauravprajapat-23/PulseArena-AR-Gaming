using System;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Threading.Tasks;
using UnityEngine;

namespace PulseArena
{
    // LAN Sprint shares a logical objective. Each phone places its own local AR anchor.
    public sealed partial class TargetLab
    {
        enum NetworkPage { Landing, Host, Join, Verify, Room, Teams }
        NetworkPage page;
        LanRoom lan;
        Task<X509Certificate2> preparingHost;
        double hostDeadline;
        LanDiscovery finder;
        string[] addresses = Array.Empty<string>();
        string localIp = "", remoteIp = "", entryCode = "", hostPin = "", networkHint = "";
        string hostKeyLabel = "";
        int addressIndex, foundIndex, visibleTarget, placementRound;
        bool scanning, placed;
        int selectedLimit = 4, roomName;
        int pendingTarget, priorScore;
        string hitHint = "";
        double hintUntil, copiedUntil;
        double lastFrame, nextPulse;
        GUIStyle fieldStyle;
        readonly LabRound sprintLayout = new LabRound();

        static bool SocketFailure(Exception e) => e is SocketException || e is NetworkInformationException ||
            e is NotSupportedException || e is NotImplementedException || e is ArgumentException ||
            e is System.Security.Cryptography.CryptographicException || e is System.IO.IOException ||
            e is System.Security.Authentication.AuthenticationException ||
            e is System.Security.SecurityException || e is UnauthorizedAccessException;

        void EnterLan()
        {
            panel = MenuPanel.Lan;
            page = NetworkPage.Landing;
            localIp = remoteIp = entryCode = hostPin = networkHint = "";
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
                networkHint = "Discovery unavailable. Use the IP, code and host key.";
            }
        }

        void OpenRoom(bool host, bool reconnect = false)
        {
            StopFinding();
            X509Certificate2 identity = null;
            TcpLanTransport first = null, second = null;
            ILanTransport transport = null;
            try
            {
                networkHint = "";
                if (host)
                {
                    var prepared = preparingHost;
                    preparingHost = null;
                    identity = prepared.GetAwaiter().GetResult();
                    first = TcpLanTransport.Listen(localIp,identity);
                    identity = null;
                    string pin = first.HostPin;
                    transport = RedundantLanTransport.Host(first);
                    first = null; // The pair owns the listener.
                    lan = LanRoom.Host(transport,LanProtocol.NewCode(),selectedMode,
                        selectedMode == LanMode.Duel ? 2 : selectedLimit,roomName);
                    hostPin = pin;
                    hostKeyLabel = "Host key   "+GroupPin(pin);
                }
                else
                {
                    // Both links, including on rejoin, must match the same in-person fingerprint.
                    first = TcpLanTransport.Connect(remoteIp,hostPin);
                    second = TcpLanTransport.Connect(remoteIp,hostPin);
                    transport = RedundantLanTransport.Join(first,second);
                    first = second = null;
                    if (reconnect)
                    {
                        if (!lan.Reconnect(transport)) { networkHint = "Rejoin expired."; return; }
                    }
                    else lan = LanRoom.Join(transport,entryCode);
                }
                transport = null; // The room now owns the transport.
                entryCode = "";
                page = NetworkPage.Room;
                if (host) FindRooms(true);
            }
            catch (Exception e) when (SocketFailure(e))
            {
                networkHint = "Secure room unavailable. Check Wi-Fi, host key and device support.";
            }
            finally
            {
                identity?.Dispose();
                first?.Dispose();
                second?.Dispose();
                transport?.Dispose();
            }
        }

        void CloseLan()
        {
            StopFinding();
            if (preparingHost != null)
            {
                // No socket is opened by the worker. A cancelled setup only discards its key.
                _ = preparingHost.ContinueWith(task =>
                {
                    if (task.Status == TaskStatus.RanToCompletion) task.Result.Dispose();
                    else _ = task.Exception;
                },TaskScheduler.Default);
                preparingHost = null;
            }
            lan?.Dispose();
            lan = null;
            remoteIp = entryCode = hostPin = hostKeyLabel = "";
            networkHint = "";
            if (scanning || placed) PowerDown();
            scanning = placed = false;
            visibleTarget = 0;
            nextPulse = copiedUntil = hintUntil = 0;
            pendingTarget = 0;
        }

        void BackLan()
        {
            if (page == NetworkPage.Teams) { page = NetworkPage.Room; return; }
            if (page == NetworkPage.Verify)
            {
                hostPin = networkHint = "";
                page = NetworkPage.Join;
                return;
            }
            if (scanning || placed) { SuspendLan(); return; }
            CloseLan();
            if (page == NetworkPage.Landing)
            {
                if (lanFromHome) { lanFromHome = false; ReturnToHome(); }
                else panel = MenuPanel.Modes;
            }
            page = NetworkPage.Landing;
        }

        void SuspendLan(string hint = "Paused. Check the table and place again.")
        {
            if (!scanning && !placed) return;
            page = NetworkPage.Room;
            if (lan != null && lan.Connected && lan.Phase != LanPhase.Finished) lan.SetPlaced(false);
            scanning = placed = false;
            visibleTarget = 0;
            pendingTarget = 0;
            hintUntil = 0;
            PowerDown();
            networkHint = hint;
        }

        void UpdateLan()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) { BackLan(); return; }
            if (preparingHost != null && Now >= hostDeadline)
            {
                // Discard a late identity through the same path as Cancel.
                CloseLan();
                networkHint = "Host setup timed out. Check Wi-Fi and try again.";
                return;
            }
            if (Foreground && preparingHost != null && preparingHost.IsCompleted) OpenRoom(true);
            long ms = (long)(Now*1000);
            try { finder?.Poll(ms); }
            catch (Exception e) when (SocketFailure(e))
            {
                StopFinding();
                networkHint = "Discovery unavailable. Use the IP, code and host key.";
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
            if (page == NetworkPage.Teams && (!lan.Connected || lan.Phase != LanPhase.Lobby))
                page = NetworkPage.Room;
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
            if (!lan.CanPlay)
            {
                art.Hide();
                visibleTarget = pendingTarget = 0;
                pressedId = presentedId = -1;
                hintUntil = 0;
                return;
            }
            if (pendingTarget != 0 && pendingTarget != lan.Objective)
            {
                hitHint = lan.Score(lan.Self) > priorScore ?
                    (lan.Mode == LanMode.Reactor ? "Drone down · +100" : "+100") : "Target changed";
                hintUntil = Now+.6;
                pendingTarget = 0;
            }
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
                var reason = room.PauseReason;
                SuspendLan(reason.Length == 0 ? "Tracking interrupted. Stay in one spot and place again." :
                    "Tracking interrupted. "+reason);
                return false;
            }
            if (lan.Shared && !StableMarker())
            {
                MarkerMoved();
                return false;
            }
            return true;
        }

        void SendPulse(Vector2 pixels, bool pressHit = false)
        {
            if (!placed || !lan.CanPlay || Now < nextPulse || visibleTarget != lan.Objective ||
                !InGameViewport(pixels) || !LanTracking()) return;
            FireVisual(pulseGun);
            double sentAt = Now;
            nextPulse = sentAt + .4;
            hintUntil = Now+.55;
            pendingTarget = 0;
            if (!pressHit && !AimingAtTarget(pixels)) { hitHint = "Miss"; return; }
            priorScore = lan.Score(lan.Self);
            if (!lan.Hit(visibleTarget)) { hitHint = "Try again"; return; }
            hitHint = "Sent";
            pendingTarget = visibleTarget;
            ProfileInput(sentAt,priorScore);
        }

        void DrawLan()
        {
            if (scanning || (placed && lan.CanPlay && visibleTarget > 0))
            {
                if (placed && !room.Camera)
                {
                    LanTracking();
                    return;
                }
                float scale = Mathf.Min(Screen.safeArea.width/604f,Screen.safeArea.height/348f);
                var center = room.Camera ? room.Camera.pixelRect.center : new Vector2(Screen.width/2,Screen.height/2);
                cross = new Vector2((center.x-Screen.safeArea.x)/scale,(Screen.safeArea.yMax-center.y)/scale);
                if (Button(new Rect(width-120,12,106,50),scanning ? "Cancel" : "Pause"))
                { SuspendLan(); return; }
                bool tracking = !scanning && room.IsTracking && room.Anchor;
                bool current = tracking && visibleTarget == lan.Objective && presentedId == visibleTarget;
                bool liveLock = current && AimingAtTarget(center);
                if (!scanning) FirstPerson(pulseGun);
                DrawReticle(liveLock);
                if (scanning)
                {
                    if (lan.Shared) { DrawMarkerStep(); return; }
                    Chip(new Rect(14,height-78,width-224,64),room.Hint,Color.white);
                    PlacementButton(new Rect(width-201,height-78,187,64));
                    return;
                }
                if (PulseSwap()) return;
                Chip(new Rect(14,12,202,50),ModeStatus(),Mint);
                if (lan.Mode == LanMode.Reactor && Button(new Rect(14,72,202,48),
                    lan.GuardArmed ? "Guard active" : lan.CanGuard ? "Guard" : "Guard spent",true,lan.CanGuard))
                {
                    if (LanTracking()) lan.Guard();
                    return;
                }
                if (lan.Shared && Button(new Rect(width-201,72,187,48),"Marker moved"))
                { MarkerMoved(); return; }
                Chip(new Rect(width/2-68,12,136,50),$"{(lan.RemainingMs+999)/1000}s left",Color.white);
                string scores = "";
                for (int i=1;i<=lan.Limit;i++)
                    if (lan.Occupied(i)) scores += $"P{i} {lan.Score(i)}{(lan.Ready(i) ? "" : " out")}   ";
                if (liveLock && hitHint == "Miss") hintUntil = 0;
                string cue = !tracking ? "Tracking lost · pausing" : Now < hintUntil ? hitHint :
                    !current ? "Updating virtual arena…" : liveLock ? "Locked · Virtual target" :
                    lan.Mode == LanMode.Duel ? "Aim at gate" :
                    lan.Mode == LanMode.Reactor ? "Tag drone" : "Aim at prism";
                if (lan.Mode == LanMode.Reactor) cue += $"   /   {lan.Team(lan.Self)} · P{lan.Self}";
                Chip(new Rect(14,height-76,width-201,62),cue+"\n"+scores.TrimEnd(),liveLock ? Gold : Color.white);
                var pulse = new Rect(width-174,height-76,160,62);
                var e = Event.current;
                if (e.type == EventType.MouseDown && e.button == 0)
                {
                    pressedId = -1;
                    if (pulse.Contains(e.mousePosition) && current && Now >= nextPulse)
                        BeginPulse(visibleTarget,liveLock);
                    if (e.mousePosition.y > 66 && e.mousePosition.y < height-82 &&
                        !(lan.Shared && e.mousePosition.x >= width-201 && e.mousePosition.y <= 120) &&
                        !(lan.Mode == LanMode.Reactor && e.mousePosition.x <= 216 && e.mousePosition.y <= 120))
                    {
                        var p = GUI.matrix.MultiplyPoint3x4(e.mousePosition);
                        SendPulse(new Vector2(p.x,Screen.height-p.y));
                        e.Use();
                    }
                }
                if (Button(pulse,"Pulse",true,Now >= nextPulse) && pressedId == visibleTarget)
                {
                    SendPulse(room.Camera.pixelRect.center,PressHit(visibleTarget));
                    pressedId = -1;
                }
                return;
            }

            Fill(new Rect(-width,-height,width*3,height*3),Navy);
            float x = (width-580)/2, y = (height-336)/2;
            Fill(new Rect(x,y,580,336),Panel);
            if (page == NetworkPage.Room) { RoomMenu(x,y); return; }
            if (page == NetworkPage.Teams) { TeamMenu(x,y); return; }
            Text(new Rect(x+16,y+10,395,48),page == NetworkPage.Host ? "Create room" :
                page == NetworkPage.Verify ? "Verify host" :
                page == NetworkPage.Join ? "Join room" : "LAN rooms",27,Mint,true,TextAnchor.MiddleLeft);
            if (Button(new Rect(x+444,y+10,120,48),"Back")) { BackLan(); return; }
            if (page == NetworkPage.Verify) { VerifyHost(x,y); return; }
            if (page == NetworkPage.Landing)
            {
                Text(new Rect(x+16,y+61,548,26),addresses.Length > 0 ?
                    "Local interface detected · Check for private Wi-Fi" : "No local address detected · Check Wi-Fi or enter an IP",
                    16,Gold,true);
                Text(new Rect(x+16,y+88,548,80),
                    "2–4 players on trusted private Wi-Fi or a hotspot. Duel, Circuit and Reactor need one shared marker. See Help & privacy → Safety & setup.",17,Soft);
                if (Button(new Rect(x+16,y+172,267,60),"Create room",true)) page = NetworkPage.Host;
                if (Button(new Rect(x+297,y+172,267,60),"Join room")) page = NetworkPage.Join;
                Text(new Rect(x+16,y+242,548,78),networkHint.Length == 0 ?
                    "TLS encrypts room data and reconnect tokens. Nearby discovery is unencrypted. Check the host key in person." : networkHint,
                    16,Gold);
                return;
            }

            bool hosting = page == NetworkPage.Host;
            if (hosting)
            {
                if (preparingHost != null)
                {
                    Text(new Rect(x+16,y+102,548,110),"Preparing a private host key…",19,Soft);
                    return;
                }
                for (int i=0;i<ModeNames.Length;i++)
                    if (Button(new Rect(x+16+138*i,y+61,134,48),ModeNames[i],(int)selectedMode==i))
                        selectedMode = (LanMode)i;
                Text(new Rect(x+16,y+111,548,36),ModeRules[(int)selectedMode],15,Soft);
                bool duel = selectedMode == LanMode.Duel;
                if (Button(new Rect(x+16,y+149,166,48),"Name · "+LanRoom.NameAt(roomName)))
                    roomName = (roomName+1)%LanRoom.NameCount;
                if (Button(new Rect(x+189,y+149,129,48),$"Limit · {(duel ? 2 : selectedLimit)}",false,!duel))
                    selectedLimit = selectedLimit == 4 ? 2 : selectedLimit+1;
                if (Button(new Rect(x+326,y+149,238,48),"Next interface",false,addresses.Length>1))
                    localIp = addresses[++addressIndex % addresses.Length];
                Text(new Rect(x+16,y+201,548,60),networkHint.Length == 0 ?
                    "Enter this phone’s Wi-Fi IPv4 below. Nearby discovery starts when you open the room." : networkHint,16,Soft);
                localIp = Field(new Rect(x+16,y+266,247,54),localIp,15);
                if (Button(new Rect(x+272,y+266,292,54),"Open private room",true,ValidIp(localIp)))
                {
                    networkHint = "";
                    hostDeadline = Now + 20;
                    preparingHost = Task.Run(TcpLanTransport.NewIdentity);
                }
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
            string joinTip = remoteIp.Length > 0 && !ValidIp(remoteIp) ? "Use a private IPv4 address." :
                entryCode.Length > 0 && !LanDiscovery.ValidCode(entryCode) ? "Use six digits, including leading zeros." :
                networkHint.Length == 0 ? "Enter an address manually if discovery is blocked." : networkHint;
            Text(new Rect(x+16+inset,y+204,548-inset,56),joinTip,16,Soft);
            if (Button(new Rect(x+16,y+266,220,54),"Paste invite"))
            {
                PasteInvite();
                return;
            }
            if (Button(new Rect(x+244,y+266,320,54),"Verify host",true,
                ValidIp(remoteIp) && LanDiscovery.ValidCode(entryCode)))
            {
                StopFinding();
                networkHint = hostPin = "";
                page = NetworkPage.Verify;
            }
        }

        const string InvitePrefix = "PulseArena-TLS";

        void PasteInvite()
        {
            // Read the clipboard only on an explicit tap. Never auto-connect after pasting.
            StopFinding();
            networkHint = "Invalid invite. Ask the host to copy it again.";
            string text;
            try { text = GUIUtility.systemCopyBuffer; }
            catch (Exception e) when (StorageError(e) || e is InvalidOperationException)
            { networkHint = "Clipboard unavailable. Enter the invite manually."; return; }
            if (string.IsNullOrEmpty(text) || text.Length > 96) return;
            var parts = text.Trim().Split(' ');
            if (parts.Length != 4 || parts[0] != InvitePrefix || !ValidIp(parts[1]) ||
                !LanDiscovery.ValidCode(parts[2]) || !TcpLanTransport.ValidPin(parts[3])) return;
            remoteIp = parts[1];
            entryCode = parts[2];
            hostPin = parts[3].ToUpperInvariant();
            networkHint = "";
            page = NetworkPage.Verify;
        }

        void VerifyHost(float x,float y)
        {
            Text(new Rect(x+16,y+64,548,32),$"{remoteIp}    /    Code {entryCode}",18,Gold,true);
            Text(new Rect(x+16,y+100,548,60),
                "Check the host key in person. Enter all 32 characters or compare each group with the host’s screen before connecting.",17,Soft);
            string input = Field(new Rect(x+16,y+166,548,48),hostPin,39);
            if (input != hostPin)
            {
                hostPin = input.Replace(" ","").ToUpperInvariant();
                networkHint = "";
            }
            bool valid = TcpLanTransport.ValidPin(hostPin);
            string hint = networkHint.Length != 0 ? networkHint : valid ? GroupPin(hostPin) :
                "Host key uses 0–9 and A–F. Leave out spaces.";
            Text(new Rect(x+16,y+216,548,46),hint,16,Gold,true);
            if (Button(new Rect(x+16,y+266,548,54),"Connect",true,valid)) OpenRoom(false);
        }

        static string GroupPin(string pin)
        {
            if (!TcpLanTransport.ValidPin(pin)) return "";
            var groups = new string[8];
            for (int i=0;i<groups.Length;i++) groups[i] = pin.Substring(4*i,4);
            return string.Join(" ",groups);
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
            Fill(box,Navy);
            return GUI.TextField(box,value,limit,fieldStyle);
        }

        void TeamMenu(float x,float y)
        {
            Text(new Rect(x+16,y+8,415,48),"Reactor squads",24,Mint,true,TextAnchor.MiddleLeft);
            if (Button(new Rect(x+444,y+8,120,48),"Back")) { BackLan(); return; }
            for (int i=1;i<=4;i++)
            {
                float left = x+16+(i-1)%2*278;
                float top = y+62+(i-1)/2*52;
                if (i > lan.Limit) continue;
                string card = !lan.Occupied(i) ? "Open seat" :
                    $"P{i}{(i == lan.Self ? " · You" : "")}   {lan.Team(i)}   {(!lan.Online(i) ? "Offline" : lan.Ready(i) ? "Ready" : "Lobby")}";
                Chip(new Rect(left,top,270,46),card,lan.Team(i) == Squad.Sun ? Gold : lan.Team(i) == Squad.Tide ? Mint : Soft);
            }
            string help = lan.Ready(lan.Self) ? "Your squad is locked while ready. Pause to change it." :
                "Switches may swap unready seats to keep squad sizes balanced.";
            Text(new Rect(x+16,y+165,548,91),"Both squads protect the same reactor. Tap Guard to block one hit per wave. "+help,16,Soft);
            if (Button(new Rect(x+16,y+268,175,51),"Sun · Triangle",lan.Team(lan.Self)==Squad.Sun,lan.CanChoose(Squad.Sun)))
                lan.Choose(Squad.Sun);
            if (Button(new Rect(x+199,y+268,174,51),"Tide · Square",lan.Team(lan.Self)==Squad.Tide,lan.CanChoose(Squad.Tide)))
                lan.Choose(Squad.Tide);
            if (lan.IsHost)
            {
                if (Button(new Rect(x+381,y+268,183,51),"Auto balance",false,lan.CanBalance)) lan.AutoBalance();
            }
            else Chip(new Rect(x+381,y+268,183,51),"Host balances",Soft);
        }

        void RoomMenu(float x,float y)
        {
            bool host = lan.IsHost, done = lan.Phase == LanPhase.Finished;
            bool lobby = lan.Connected && lan.Phase == LanPhase.Lobby;
            Text(new Rect(x+16,y+6,done ? 385 : 215,48),done ? "Results · "+ModeNames[(int)lan.Mode] :
                ModeNames[(int)lan.Mode],21,Mint,true,TextAnchor.MiddleLeft);
            if (lobby && lan.Mode == LanMode.Reactor && Button(new Rect(x+236,y+6,89,48),"Teams"))
            {
                SuspendLan();
                page = NetworkPage.Teams;
                return;
            }
            if (lobby && host && Button(new Rect(x+331,y+6,108,48),Now < copiedUntil ? "Copied" : "Copy invite"))
            {
                try
                {
                    GUIUtility.systemCopyBuffer = $"{InvitePrefix} {localIp} {lan.RoomCode} {hostPin}";
                    copiedUntil = Now+2;
                }
                catch (Exception e) when (StorageError(e) || e is InvalidOperationException)
                { networkHint = "Clipboard unavailable. Share the details in person."; }
            }
            if (Button(new Rect(x+445,y+6,119,48),host ? "End room" : "Leave room"))
            {
                CloseLan();
                page = NetworkPage.Landing;
                return;
            }
            if (!lan.Connected)
            {
                string identity = lan.Self == 0 ? remoteIp : $"{lan.Name} · P{lan.Self} · {lan.Score(lan.Self)} pts";
                Text(new Rect(x+16,y+64,548,43),identity,18,Gold,true);
                Text(new Rect(x+16,y+111,548,104),lan.Status+"\n"+(networkHint.Length > 0 ? networkHint :
                    lan.CanReconnect ? "Check Wi-Fi. Rejoin and place again to restore play." :
                    lan.Connecting ? "Checking secure connection…" : "Check the host key and ask for a new invite."),17,Soft);
                if (lan.CanReconnect)
                {
                    if (Button(new Rect(x+120,y+222,340,54),$"Rejoin · {lan.RetrySeconds}s",true))
                        OpenRoom(false,true);
                }
                else if (!host && !lan.Connecting && Button(new Rect(x+120,y+222,340,54),"Join another room",true))
                { CloseLan(); page = NetworkPage.Join; }
                return;
            }
            string address = host ? $"{localIp}    /    Code {lan.RoomCode}" :
                $"P{lan.Self}    /    Last update {lan.UpdateAgeMs} ms ago";
            address = $"{lan.Name} · {lan.Count}/{lan.Limit}   /   "+address;
            if (done) address = $"Round {lan.Round}   /   Room scores only · No solo rewards";
            else if (lan.Shared) address += $"    /    Ref {lan.AlignmentRevision}";
            Text(new Rect(x+16,y+56,548,32),address,17,Gold,true);
            bool showPin = lobby && host;
            if (showPin) Text(new Rect(x+16,y+88,548,24),hostKeyLabel,16,Mint,true);
            for (int i=1;i<=4;i++)
            {
                string label = !lan.Occupied(i) ? "Empty" : !lan.Online(i) ? "Offline" :
                    done ? "Finished" : lan.Ready(i) ? "Placed · Ready" : lan.Placed(i) ? "Placed · Waiting" : "Needs placement";
                if (lan.Shared && lan.Placed(i)) label += $" {lan.Quality(i)}%";
                if (i > lan.Limit) continue;
                string age = host && i > 1 && lan.Online(i) ? $"    {lan.PeerAgeMs(i)} ms ago" : "";
                string who = $"P{i}" + (i == 1 ? " Host" : "") + (lan.Self == i ? " · You" : "");
                if (lan.Team(i) != Squad.None) who += " · "+lan.Team(i);
                Chip(new Rect(x+16,y+(showPin ? 113+23*(i-1) : 90+29*(i-1)),548,showPin ? 22 : 27),
                    $"{who}   /   {label}   /   {lan.Score(i)} pts{age}",i == lan.Self ? Mint : Soft);
            }
            string tip = done ? MatchSummary() :
                room.IsTooHot ? room.PauseReason :
                networkHint.Length != 0 ? networkHint :
                Now < copiedUntil ? "Invite copied. Share privately and compare host keys in person." :
                lan.Shared && placed && !lan.Ready(lan.Self) ? $"Marker fit {frame.Quality}% in {scanDuration:0.0}s. Confirm the same sheet, then tap Ready." :
                lan.Shared && placed && lan.Frozen ? "Clock paused. Waiting for players to realign and tap Ready." :
                lan.Shared && !placed ? "Clear a private table. Stay in one spot. Aim at O, F, R, then O on the same sheet." :
                placed && !lan.Ready(lan.Self) ? "Tap Ready when you’re comfortable. Pause releases the camera." :
                placed ? "Waiting for ready players. Tap Pause to release the camera." :
                "Stay in one spot in a clear, private space. Scan a table with the camera. Then tap Ready.";
            bool reset = lan.Shared && !done;
            Text(new Rect(x+16,y+207,reset ? 376 : 548,56),tip,16,Soft);
            if (reset && Button(new Rect(x+400,y+210,164,49),"Marker moved"))
            { MarkerMoved(); return; }
            if (done)
            {
                if (host && Button(new Rect(x+16,y+271,268,51),"Rematch",true) && lan.Rematch()) FindRooms(true);
                if (!host) Chip(new Rect(x+16,y+271,268,51),"Host can start a rematch",Soft);
                if (Button(new Rect(x+296,y+271,268,51),host ? "End room & home" : "Leave & home"))
                { CloseLan(); lanFromHome = false; ReturnToHome(); }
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
