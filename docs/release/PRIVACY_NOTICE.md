# Pulse Arena AR privacy notice

**Internal draft · 21 December 2026 · Android 0.1.0**
This draft describes the default game. It is on hold for publisher identity, an active privacy contact, confirmation of service and backup settings, and an effective date. No public policy URL has been approved.

## Playing as a guest

Pulse Arena AR is designed for adults. You confirm your age and choose an alias. The game creates a local guest ID. It saves your alias, settings, equipment, solo results, rewards and recovery copies on your device so you can resume play. Local files can contain readable information. Avoid putting personal information in your alias.

You do not need a game account. This version does not enable advertising, payment processing, internet matchmaking or a hosted leaderboard.

## Camera and Google services

AR play uses the rear camera and motion sensors to track your table and place virtual objects. You can decline camera access and choose **Screen practice**. You can also revoke permission in Android settings. AR play will be unavailable until you restore access.

Google provides [Google Play Services for AR](https://play.google.com/store/apps/details?id=com.google.ar.core), also called ARCore. For analytics and service quality, Google collects AR usage and diagnostic information, including performance data. Google also collects an account identifier when you are signed in to Google or a device identifier otherwise. See the [Google Privacy Policy](https://policies.google.com/privacy) and [ARCore data disclosure](https://developers.google.com/ar/develop/play-safety-label). Initial setup or service updates may require a connection.

The game uses local placement. It does not intentionally record your camera view, send camera frames to other players or use ARCore Cloud Anchors or Geospatial mapping. Keep people and private documents out of view.

## Private rooms

Local multiplayer is optional. Nearby discovery uses network broadcasts. Joining a room exposes network addresses and exchanges room and session details, player seats, teams, readiness, placement quality, actions, scores and timing with other devices. The host uses a temporary credential for reconnection. Game logic keeps room state in memory during play and recovery. The game does not control copies another device may keep.

**Check the host key in person before connecting.** Two encrypted connections carry each game message, including reconnection details. Nearby discovery is unencrypted. Other devices can see network addresses and discovery messages. Only play with people you trust on an isolated private network. Share invitations in person. Play solo to avoid room traffic.

## Your controls

- **Help & privacy → Copy summary** puts your alias and progress on the device clipboard. Copying a room invitation includes the local address, code and public host fingerprint. **Paste invite** reads the clipboard when you tap it. Clipboard history and copies you share are outside the game's control.
- **Help & privacy → Reset data → Erase local data** removes the local guest, settings, equipment and progress, including game recovery copies. These records otherwise remain available for future sessions. Reset cannot remove clipboard contents, copies on other devices, system backups or data held by Google.
- **Help & privacy → AR & data** has links to Google's policy and service information. Opening a link leaves the game for the selected provider.

## Publisher review before use

Confirm the publisher’s legal name and privacy contact, applicable player rights and request process, retention and deletion periods, any Unity diagnostics and OS backup or transfer behavior. Reconcile this text with the [Data safety worksheet](DATA_SAFETY.md), resolved SDKs and device observations. Add a working public privacy link to the game and the listing after separate authorization. Verify room protection on hardware and review the remaining discovery metadata.
