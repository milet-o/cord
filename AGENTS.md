# AGENTS.md

Guidance for anyone (human or AI agent) working on Cord.

## Quota & context efficiency (mandatory for AI agents)

1. **Use the Codebase & Line-Range Map below FIRST — never scan folders or read whole large files.**
   - Do **not** run broad directory scans or read entire 500–4,100 line files (`index.html`, `WebShareServer.cs`, `ConsoleWebShare.cs`, `D3D11FrameGenerator.cs`, etc.).
   - Look up the exact file and line range in this document and call `read_file` with a tight `StartLine`–`EndLine` window (typically 60–160 lines).
2. **Batch every turn in parallel.**
   - Issue all independent `read_file` slices, targeted `Select-String` lookups, or `edit_file` calls in **one** turn. Never read or edit one file per turn, and never re-read unchanged lines.
3. **Windows / PowerShell 5.1 environment (get commands right on the first try):**
   - .NET 10 SDK is at `C:\Users\felipe\AppData\Local\Microsoft\dotnet-sdk-10` — always prefix CLI calls with `$env:DOTNET_ROOT = "C:\Users\felipe\AppData\Local\Microsoft\dotnet-sdk-10"` and invoke `"$env:DOTNET_ROOT\dotnet.exe"`.
   - Git is at `D:\Git\cmd\git.exe`; GitHub CLI is at `C:\Program Files\GitHub CLI\gh.exe`.
   - PowerShell 5.1 does **not** support `&&` and `Select-String` has **no** `-Recurse` flag. Chain commands with `; if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }` and search via `Get-ChildItem -Path src -Recurse -Filter *.cs | Select-String -Pattern "..."`.
   - Before building after `index.html` or `admin.html` edits, syntax-check the embedded `<script>` block with `node --check`.
   - Portable Windows build target: `d:\programas\cord\publish\Cord.exe` (`Stop-Process -Name Cord,cloudflared -Force -ErrorAction SilentlyContinue` before cleaning `publish\` and running `dotnet publish src/Cord.App/Cord.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o d:\programas\cord\publish`).
   - **Never** print or log user secrets from `%APPDATA%\Cord\` (`consoles.json`, `account.json`, `settings.json`, nonces, tokens, or keys).
4. **Keep this map current.** When adding files or shifting major sections (>30 lines), update the line ranges below in the same change.

## What Cord is

Cord is a cross-platform (Windows and Linux first) PlayStation 5 Remote Play client written in
C# / .NET. The scope is deliberately small: sign in, add a PS5, play. It should feel like the
official Remote Play app, but with more control over resolution, frame rate, codec and bitrate.

Out of scope unless explicitly requested: PS4 support and remote play over the internet through
Sony's servers. Playing from another network is covered by console sharing (a port relay on the
console's network, see `docs/architecture.md`) and Web Share (browser streaming hosted by the
owner's PC over Cloudflare Tunnel).
Do not add features beyond this scope without asking.

## The protocol documentation is the source of truth

- `docs/protocol/` documents the Sony Remote Play protocol. Code that speaks the protocol is
  implemented **from these documents**.
- Open source projects like Chiaki are used only to understand how the protocol works. Do not
  copy or port their code line by line. When something is unclear, study the reference, update the docs first, then
  implement.
- Any protocol discovery, correction or open question found while coding **must** be written
  back to `docs/` in the same change. Docs that disagree with the code are a bug.
- Architectural decisions go in `docs/architecture.md`. New third-party dependencies go in
  `docs/dependencies.md`, with their license.

## Definition of done

A task is only done when all of the following are true:

1. The code builds with no warnings (`dotnet build` with warnings treated as errors).
2. Tests exist for the new behavior and pass (`dotnet test`). Protocol code (parsers, crypto,
   packet formats, FEC) must have unit tests with known vectors or round-trip tests.
3. The change was exercised for real when it touches runtime behavior (for example, the app
   was run against a console, or a tool was used to check the output), or the report clearly
   says that this could not be done and why.
4. `docs/` reflects the change.

Never report a task as complete if a test fails or a step was skipped. Say what failed.

## Code guidelines

- Clean code: small focused types, clear names, no dead code, no speculative abstractions.
- Strict separation between projects (see `docs/architecture.md`). Protocol code never
  depends on UI, rendering or platform APIs. The UI never talks to sockets directly.
- Prefer the .NET base class library (`System.Security.Cryptography`, `System.Net.Sockets`,
  `System.Buffers.Binary`, `System.IO.Pipelines`) before adding a package.
- Use `Span<T>`/`Memory<T>` and pooled buffers on hot paths (packet parsing, decryption,
  frame reassembly). Avoid allocations per packet.
- Async I/O with `CancellationToken` everywhere a network operation can block.
- Nullable reference types enabled; treat warnings as errors.
- Comments in English and only where they add information the code cannot express (for
  example, why a protocol quirk exists). No comments that restate the code.
- All documentation, identifiers, log messages and commit messages are in English.
- Note on Dear ImGui text: `Widgets.Text()` escapes `%` to `%%` because native `ImGui.TextWrapped` formats `%` via UCRT `printf` and aborts (`0xc0000409`) on bare `%`.

## Repository layout & file map

Version & repo metadata live centrally in `Directory.Build.props` (`<Version>`, `<CordGitHubRepo>`).

### `docs/`
- `docs/architecture.md` (216L): Project boundaries, threading, D3D11/WebGL2 pipeline, UI pages, Audio+Pad, Web Share, relay, storage.
- `docs/dependencies.md` (55L): Third-party packages and licenses.
- `docs/protocol/`: `README.md`, `01-discovery.md` (DDP UDP 9302 / wake), `02-psn-account.md`, `03-rpcrypt.md`, `04-registration.md` (PIN pairing & `RP-Application-Reason` codes; PS5 `0x80108b10` `InUse` teardown takes ~8–9 s clean, ~15 s unclean), `05-session-request.md` (`/sie/ps5/rp/sess/init`), `06-ctrl.md` (TCP 9295 ctrl channel), `07-takion.md` (UDP 9296 transport), `08-stream-crypto.md` (ECDH + `GkCrypt` GMAC), `09-stream-connection.md` (`BIG`/`BANG`/`STREAMINFO`/`LaunchSpec`), `10-senkusha.md` (UDP 9297 RTT probe), `11-video.md`, `12-audio.md`, `13-input.md`, `14-congestion.md`.

### `src/Cord.Protocol` (pure protocol, BCL + Google.Protobuf only)
- Root: `RemotePlaySession.cs` (100L: full `ConnectAsync` sequence `SessionRequest -> CtrlChannel -> Senkusha -> StreamConnection`), `RemotePlayException.cs` (60L: `RemotePlayError` & `FromApplicationReason`), `PsnAccountId.cs` (34L).
- `Discovery/`: `DiscoveryClient.cs` (95L), `DiscoveryMessages.cs` (83L), `WakeupCredential.cs` (23L), `DiscoveredConsole.cs`, `ConsoleState.cs`.
- `Registration/`: `RegistrationClient.cs` (114L), `RegistrationMessages.cs` (86L), `RegisteredConsole.cs`.
- `Session/`: `SessionRequest.cs` (60L), `CtrlChannel.cs` (350L: `58–122` connect & sessionId wait, `137–168` DualSense features & dispose, `170–231` HTTP request/headers, `233–350` encrypted message framing & passcode/heartbeat loop), `SessionSecrets.cs`, `CtrlMessageType.cs`, `VideoCodec.cs`.
- `Takion/`: `TakionConnection.cs` (542L: `61–110` UDP socket/DSCP/handshake, `134–230` reliable `DATA` chunking, feedback, congestion, `FlushUnacknowledgedAsync`, dispose, `231–345` `INIT`/`COOKIE` handshake, `346–542` receive/retransmit/ACK loops), `TakionPackets.cs` (180L), `KeyPosTracker.cs`, `TakionPacketType.cs`, `ITakionHandler.cs`.
- `Stream/`: `StreamConnection.cs` (377L: `77–158` `ConnectAsync` & clean `DISCONNECT` `DisposeAsync`, `160–243` `OnData` & `OnAvPacket` with `AudioOnly` video-skip, `245–315` `StartAsync` `BIG`->`BANG`->`STREAMINFO`, `317–377` 200 ms congestion + 1 s heartbeat + protobuf handler), `Senkusha.cs` (170L), `PacketStats.cs` (118L), `LaunchSpec.cs` (106L), `StreamOptions.cs` (22L: includes `ForAudioAndController`), `takion.proto` (184L).
- `Crypto/`: `GkCrypt.cs` (163L), `RpCipher.cs` (122L), `GHash.cs` (110L), `RpCryptTables.cs` (50L), `StreamKeyExchange.cs` (49L).
- `Av/`: `VideoReceiver.cs` (179L), `FrameAssembler.cs` (134L), `CauchyFec.cs` (116L), `AvPacket.cs` (84L), `AudioReceiver.cs` (80L), `Gf256.cs` (48L).
- `Input/`: `FeedbackSender.cs` (182L), `FeedbackEncoding.cs` (106L), `ControllerState.cs` (61L), `HistoryRecorder.cs` (45L).
- `Http/`: `RpHttpConnection.cs` (108L), `RpHttpResponse.cs` (68L). `Net/`: `LocalNetwork.cs` (67L).

### `src/Cord.Media`, `src/Cord.Psn`, `src/Cord.Relay`
- `Cord.Media`: `ReplayBuffer.cs` (393L: 30 s ring buffer + pure-.NET fragmented MP4 muxer), `VideoDecoder.cs` (258L: FFmpeg D3D11VA/VAAPI/SW), `FfmpegLibrary.cs` (134L), `GpuVideoFrame.cs` (54L), `OpusAudioDecoder.cs` (40L), `DecodedVideoFrame.cs` (39L).
- `Cord.Psn`: `PsnAuthClient.cs` (144L), `PsnOAuthOptions.cs` (34L).
- `Cord.Relay`: `UdpRelay.cs` (204L), `TcpRelay.cs` (128L), `ConsoleRelay.cs` (100L), `RelayClientFilter.cs` (69L), `IConsoleRelay.cs`.

### `src/Cord.Core`
- `Account/AccountStore.cs` (52L); `Storage/`: `AppPaths.cs` (44L), `JsonFile.cs` (40L), `SecretProtector.cs` (28L), `SecretText.cs` (29L).
- `Settings/`: `AppSettings.cs` (144L: `StreamQuality`, `WebShareSettings`, `AppSettings` with GPU Boost), `SettingsStore.cs` (51L), `QualityPreset.cs` (39L), `ResolutionJsonConverter.cs` (20L).
- `Consoles/`: `ConsoleBrowser.cs` (159L), `AdaptiveBitrateController.cs` (88L), `ConsoleRegistry.cs` (85L), `ConsoleSharing.cs` (76L), `ConsoleWebShare.cs` (1,568L — **see line map below**).

### `src/Cord.WebShare`
- `WebShareServer.cs` (2,030L — **see line map below**), `TelegramOwnerBot.cs` (452L: long-polling owner bot for room approvals/locks/clips/rest), `CloudflareTunnel.cs` (175L: Quick & Named `cloudflared` process runner), `WebShareContracts.cs` (161L: `WebStreamState`, `WebStreamQualityRequest`, `WebShareStatus`, `IWebShareCallbacks`), `AnnexBVideoInspector.cs` (134L), `IpGeoResolver.cs` (122L), `WebMediaProtocol.cs` (77L), `DailyPasswordGenerator.cs` (48L).
- `Assets/index.html` (4,585L — **see line map below**), `Assets/admin.html` (461L — **see line map below**).

### `src/Cord.App` (desktop executable)
- Root: `Program.cs` (401L — **see line map below**), `AppChangelog.cs` (107L), `AppServices.cs` (75L), `AppVersion.cs` (55L).
- `Platform/`: `SystemTray.cs` (386L: Win32 tray icon & context menu), `D3D11Host.cs` (373L: `FlipDiscard` swap chain, frame latency waitable object, device-lost handling), `SdlHost.cs` (303L: SDL3 window, DPI/usable display bounds clamping, render loop), `WindowsTiming.cs` (62L), `FrameLimiter.cs` (50L), `WindowIcon.cs` (32L).
- `Streaming/`: `StreamController.cs` (539L — **see line map below**), `PooledFrameQueue.cs` (163L), `LatencyTracker.cs` (105L), `StreamEndMessages.cs` (24L).
- `Video/`: `D3D11FrameGenerator.cs` (1,214L — **see line map below**), `VideoPresenter.cs` (408L: `129–245` `Draw` & `DrawDirectD3D11`, `246–365` SDL fallback), `FramePacer.cs` (180L), `D3D11ShaderCompiler.cs` (96L).
- `Audio/`: `HapticsOutput.cs` (153L: USB DualSense 4ch PCM), `AudioOutput.cs` (40L: SDL audio stream with configurable 40 ms / 80 ms latency cap).
- `Input/`: `KeyboardInput.cs` (258L: `DefaultBindings`, `GtaVPreset` Space=Jump/Shift=Sprint, smoothed mouse velocity with `ApplyRadialMouseDeadzoneLift`, middle-click `R3`), `GamepadInput.cs` (184L), `DualSenseEffects.cs` (33L).
- `Updating/`: `UpdateManager.cs` (287L), `GitHubUpdateService.cs` (239L), `AppUpdater.cs` (175L: portable `.zip` PowerShell swap), `SemanticVersion.cs` (118L).
- `Ui/`: `HomeScreen.cs` (594L — **see line map below**), `SettingsScreen.cs` (594L — **see line map below**), `Widgets.cs` (433L), `StreamOverlay.cs` (405L), `GuideScreen.cs` (294L: 5-page onboarding guide), `Theme.cs` (258L), `Shell.cs` (247L: topbar, page router, update badge/popup), `PairingPanel.cs` (184L), `SignInPanel.cs` (175L), `SetupScreen.cs` (153L), `UpdatePopup.cs` (115L), `Logo.cs` (104L), `ChangelogScreen.cs` (82L), `WakeAndPlay.cs` (64L), `ForgetConsoleDialog.cs` (51L), `PairScreen.cs` (50L), `ManualSearch.cs` (47L), `BackgroundJob.cs` (43L), `ConsoleStatus.cs` (41L), `SetupFlow.cs` (39L), `QualityPicker.cs` (36L), `Icons.cs` (33L).

### `tests/` (one test project per `src/` project)
- `Cord.Protocol.Tests`: `AvTests`, `RpCipherTests`, `StreamCryptoTests`, `Discovery*Tests`, `InputTests`, `RegistrationTests`, `SessionTests`, `SenkushaTests`, `StreamConnectionTests`, `TakionConnectionTests`.
- `Cord.Media.Tests`: `MediaTests`, `ReplayBufferTests`, `ZeroCopyTests` (requires hardware GPU; filtered out on headless Windows CI in `.github/workflows/ci.yml`), `FfmpegLibraryTests`.
- `Cord.WebShare.Tests`: `WebShareServerTests` (606L), `ConsoleWebShareTests` (300L), `TelegramOwnerBotTests` (144L), `WebMediaProtocolTests`, `DailyPasswordGeneratorTests`, `AnnexBVideoInspectorTests`.
- `Cord.App.Tests`: `LauncherLogicTests`, `LauncherRenderTests`, `D3D11ShaderTests`, `FramePacerTests`, `HapticsOutputTests`, `GamepadFeedbackTests`, `AppVersionTests`.
- `Cord.Core.Tests`, `Cord.Relay.Tests`, `Cord.Psn.Tests`.

---

## Detailed line-range maps for large files

### 1. `src/Cord.WebShare/Assets/index.html` (~4,566 lines)
Single-file embedded Web Share guest SPA (HTML + CSS + WebGL2 shaders + AudioWorklet + WebCodecs + input).

| Lines | Section / Responsibility |
|---|---|
| `1–320` | `<head>`, CSS variables (dark/light themes), topbar, gate cards, lobby cards, `#cooldownBox` bar, buttons, custom quality sliders, keyboard legend grid |
| `321–449` | Stream View CSS (`#streamView`), `#cornerStats`, `#partyOverlay` list, `#hud` auto-hide bar, `#gpuBoostPopover` controls, `#psUnlockModal` |
| `450–635` | Mobile Top Pill Bar (`#mobileTopBar`), frosted quick-menu `#hud` modal, portrait split deck, leashed DualSense touch overlay (`#touchLeftZone`, `#touchLookPad`, `#touchStickL`/`R`, D-pad, face diamond, L1/L2/R1/R2, L3/R3), lobby mobile rules |
| `636–705` | `<body>` topbar (`#themeToggleBtn`, `#playerChip`), `#nameGate` (name + optional daily password), `#waitingGate` (approval queue) |
| `706–866` | `#launcher` left & right columns: status, cooldown, quality presets, room members, live speed/ping, GPU Boost & Frame Gen, controller card (`#kbdPresetRow`, `#mouseSensSlider`, `#kbdLegend`) |
| `867–1027` | `#streamView` DOM: `<canvas>`, `#mobileTopBar`, `#touchOverlay` (`880–914`), `#cornerStats` & `#partyOverlay` (`918–940`), `#hud` (`942–1012`), `#psUnlockModal` |
| `1028–1231` | `<script>` bootstrap: query token `t`, theme toggle (`applyPageTheme`), DOM bindings (`1049–1160`), runtime state (`mouseAccum*`, `smoothMouse*`, `hasConnectedGamepad`, `touchMode`, `cooldownTotalMs`) |
| `1232–1278` | `WORKLET_CODE`: inline `RingAudioProcessor` `AudioWorkletProcessor` (48 kHz stereo PCM ring buffer with drift drop above 1,440 samples / 30 ms) |
| `1279–1442` | HTTP helpers (`apiUrl`, `apiHeaders`), gate switchers, banners, `syncCustomPanel`, `gpuBoost` & `frameGen` settings load |
| `1443–1978` | `createVideoRenderer` part 1: WebGL2 (`preserveDrawingBuffer: false`) / 2D setup & GLSL ES 3.00 shaders (`fsLuma`, `fsDownsample`, `fsMad`, `fsCondCopy`, `fsOpticalFlow`, `fsFlowSmooth`, `fsSource`) |
| `1979–2401` | `createVideoRenderer` part 2: lazy FrameGen FBO/PBO allocation (`ensureVideoFbos`, `ensureFrameGenFbos`), cadence readback, `computeOpticalFlow`, `renderToCanvas`, FG status |
| `2402–2665` | `createVideoRenderer` part 3: `ingestVideoFrame`, 2-slot jitter `frameQueue`, VSync `rafTick` & direct fallback when VSync off |
| `2666–2955` | `parseSelectedQuality`, `saveAndSyncGpuBoost`, `saveAndSyncFrameGen`, `cycleFrameGenMode`, `wireGpuBoostControls`, `updateCooldownUi` |
| `2937–3110` | `updateNetworkRecommendation`, `runSpeedTest` `/api/speedtest`, `buildMemberRow` & `renderMembers` |
| `3111–3320` | `updateStatusUi`, `enterStreamView` (silent HUD on touch, auto-hiding `#portraitHint`), `leaveStreamView`, `wakeHud`, AudioContext/Worklet, `closeDecoders` |
| `3321–3622` | `configureMedia` WebCodecs `VideoDecoder` + `AudioDecoder`, `requestKeyframe`, `handleBinaryPacket`, `connectWebSocket`, `KEY_PRESETS` (`gta5` Space=Jump / Shift=Sprint, `classic`) |
| `3623–4115` | Global `TouchEvent` virtual DualSense (`#touchLeftZone` leashed floating stick, swipe `#touchLookPad`, slideable multi-touch buttons, desktop mouse-test fallback, `#mobileMenuBtn`/`#mobileFsBtn`) |
| `4116–4362` | Desktop keyboard & smoothed mouse velocity + 2D radial deadzone lift (`liftRadialDeadzone`), `encodeControllerState`, cached gamepad polling, 250 Hz `inputTick` |
| `4363–4566` | Action listeners (`/api/wake`, `/api/disconnect`, `/api/rest`, `/api/clip`, PS unlock modal, fullscreen/leave/stop), adaptive `netStats`, `hudMobileStats` & telemetry timers |

### 2. `src/Cord.WebShare/Assets/admin.html` (~461 lines)
Owner mobile `/admin` PWA: `1–148` CSS, `150–250` HTML cards (stream status, pending approvals, room members, security toggles, clip/rest/disconnect actions), `251–459` JS (`sendAction` to `/admin/api/action`, `render`, `/admin/ws` live updates).

### 3. `src/Cord.WebShare/WebShareServer.cs` (~2,019 lines)
| Lines | Section / Responsibility |
|---|---|
| `22–215` | Fields, constructor, `Port`/`Token`/`AdminKey`/`LocalUrl`, `UpdateSecurityConfig`, `RegenerateToken`, `GetRoomMembers`, `GetPendingClients` |
| `216–382` | `ApproveClient`, `DenyClient`, `KickClient`, `AssignControl`, `TryUnlockPsButton`, stream dimension/audio properties |
| `383–629` | Media & state fan-out (`OnStreamInfo`, `OnVideoFrame`, `OnAudioFrame`, `OnRumble`, `OnStreamEnded`, `BroadcastStatus`, `BroadcastAdminState`, `BuildAdminSnapshot`, `DisposeAsync`) |
| `630–933` | `AcceptLoopAsync`, `HandleTcpClientAsync` HTTP router (`/`, `/logo.png`, `/api/status`, `/api/wake`, `/api/disconnect`, `/api/rest`, `/api/clip`, `/api/speedtest`, `/ws`), `HandleAdminHttpAsync` (`/admin`, `/admin/api/*`, `/admin/ws`) |
| `934–1283` | `RunAdminWebSocketAsync`, `RunWebSocketClientAsync`, `HandleJoinAsync`, `PromoteToApprovedLocked`, `PassControl`, `HasApprovedRequester`, `HasControlPermission`, token/key constant-time checks |
| `1284–1616` | RFC 6455 handshake, HTTP header/body reader, speedtest payload writer, `ResolveAppVersion` + `LoadHtmlTemplate`, internal records/enums |
| `1617–1710` | `AdminSocket`: non-blocking channel send loop & close handshake |
| `1711–2019` | `WebClient`: priority/video bounded channels, keyframe gate, `DisposeAsync`, `SendLoopAsync`, `ReceiveLoopAsync` (15-byte binary controller frame + `HandleTextMessageAsync` for `join`/`ping`/`passControl`/`unlockPs`/`requestKeyframe`/`netStats`/`visibility`/`wake`/`disconnect`) |

### 4. `src/Cord.Core/Consoles/ConsoleWebShare.cs` (~1,488 lines)
| Lines | Section / Responsibility |
|---|---|
| `24–187` | Constants (`PostDisconnectCooldown = 9s`, `WakeTimeout = 45s`), fields, `SetLocalSessionEvictor`, URLs, room properties, `ControllerAllowed`, `CooldownRemainingSeconds` |
| `188–405` | `Start`, `RefreshSecurityFromSettings`, `RequestStop`, `Stop`, `StartTunnelBackground`, `DetachRuntimeResources`, `DisposeDetachedAsync` |
| `406–648` | Moderation wrappers, `RotateDailyPassword`, `Follow`, `DetachWebOwnedSessionForLocalPlayAsync`, `AttachLocalStream` / `DetachLocalStream`, `Publish*`, `TryGetRemoteInput`, `PutConsoleToRestAsync`, `SaveClip` |
| `649–895` | `IWebShareCallbacks`: `GetStatus`, `RequestWakeAndConnectAsync` (cancels active web session, tracks `hadEstablishedWebSession`), 20 s no-client auto-disconnect (`HandleClientCountChanged`), `OnRemoteControllerState` (PS lock filter + idle keyframe resume) |
| `896–1055` | `ExecuteAdminActionAsync`, adaptive congestion callbacks (`OnActiveControllerNetworkSignal`), `ITelegramBotActions` |
| `1056–1168` | `BuildSecurityConfig`, `StartTelegramIfConfigured`, game-exit auto-lock (`CaptureLockedGameIfNeeded`, `EvaluateGameExitLock`), `RefreshEntry`, `ExtendCooldown` |
| `1169–1488` | `RunWebOwnedSessionAsync` (eviction, wake loop, 9 s cooldown countdown, session lifetime, `finally` task cleanup), `ConnectWithRetriesAsync` (8 attempts), `FormatStartupError`, `WebSessionSink` |

### 5. `src/Cord.App` key files
- **`Program.cs` (401L)**: `21–69` SDL/D3D11/ImGui/services/tray setup; `70–131` `PlayRequested`, `AudioPadRequested` (500 Hz headless Audio + Pad toggle), `SetLocalSessionEvictor`; `143–252` main event pump (`F1` overlay, `F7` FrameGen, `F8` mouse stick, `F9` clip, `F11` fullscreen, 1 ms timer scope); `253–288` hidden-window tray loop; `290–369` render, 250 Hz/500 Hz `EndFrame` input polling, & TDR exit dialog; `376–401` `MergeControllerInput` & `ShowDeviceLostDialog`.
- **`Streaming/StreamController.cs` (552L)**: `113–139` `Start` & `StartAudioOnly`; `163–233` `Statistics`, `StopAsync`/`StopCoreAsync`, `DisposeAsync`; `235–352` `IStreamSink` (`OnStreamInfo` 40 ms vs 80 ms audio, `OnVideoFrame`, `OnAudioFrame`, feedback); `353–414` `ConnectAsync` (detaches Web Share + retries `InUse`); `431–513` `DecodeLoop` (MMCSS `"Games"`) & `SideChannelLoop` (replay + WebShare).
- **`Ui/HomeScreen.cs` (594L)**: `42–160` `Draw`, Audio+Pad banner & Console Sharing banner; `161–313` `DrawWebShareBanners` (links, pending approvals, room members, tray/lock/rest buttons); `332–552` responsive console card grid (`Play` / `Audio` / `Web` buttons & wake triggers).
- **`Ui/SettingsScreen.cs` (518L)**: `106–161` Quality & custom bitrate; `162–220` Display, FrameGen, Sharpness, Audio; `221–334` Web Share security, Cloudflare Named Tunnel & Telegram bot setup; `335–357` Paired consoles; `358–460` Keyboard & Mouse remapper (`GTA V (PC)` & `Reset defaults` presets); `461–518` Advanced & update check.
- **`Video/D3D11FrameGenerator.cs` (1,214L)**: `115–275` GPU/CPU frame ingest, async 16×16 luma MAD readback, `ComputeOpticalFlow`; `276–365` `Draw`, `Clear`, `Dispose`; `366–715` D3D11 compute/pixel binding & texture pool management; `716–1214` embedded `HlslSource` (`CS_YuvToRgbaAndLuma` manual 4-tap `Load()` bilinear chroma, `CS_DownsampleLuma`, `CS_ComputeMad`, `CS_OpticalFlow`, `CS_FlowSmooth`, `PS_PresentFrameGenCas` warp + deband + FidelityFX CAS + GPU Boost).

## Workflow

- Keep commits focused, with messages that explain why.
- Run `dotnet build` and `dotnet test` before every commit.
- When behavior differs between the docs and a real console, the console wins: fix the docs.
