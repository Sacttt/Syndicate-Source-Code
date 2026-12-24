# Syndicate Development Notes

> Living project log for decisions, known issues, completed work, security observations, and future tasks.
>
> **Active development branch:** `chapter-1-season-1-dev`
>
> **Current target:** Fortnite Chapter 1 Season 1, client build **1.8.2** (CL 3741772, Unreal Engine 4.16).
>
> Keep this document updated when a bug is fixed, a feature is added, an important decision is made, or an investigation produces a useful result. Distinguish verified facts from assumptions and open questions.

## 1. Project direction and working rules

- Use `SyndicateClassic/` as the starting point for the Season 1 implementation. The repository root product targets a later Chapter 1 build and is not the initial Season 1 foundation.
- Initial goal: get a reliable local Season 1 (1.8.2) backend and game server working, then verify login, lobby, matchmaking, match joining, and actual gameplay.
- Later goal: add a version-selection system so supported Fortnite versions can be selected independently, with per-version configuration and compatibility handling. Do not claim a version is supported merely because it appears in the launcher.
- Make development changes on `chapter-1-season-1-dev`. Do not make project changes on `main` unless explicitly agreed.
- Prefer small, reviewable commits and automated tests. Do not commit secrets, credentials, personal data, player data, game files, generated binaries, or build output.
- Never claim a local Windows build or test passed unless it was actually run and its output was checked. GitHub Actions results and user-run local results should be recorded separately.

## 2. Current environment and setup

### Confirmed working

- Windows development machine.
- Node.js v24.18.0.
- .NET SDK 8 installed.
- MongoDB installed and running as a Windows service.
- MongoDB Compass installed.
- Local MongoDB configured for loopback access on port **27028**.
- Syndicate backend starts and connects to MongoDB.
- Launcher publishing completed, but the first real startup test found that the process stayed alive without a window. The log identified a missing compiled WPF resource; launcher recovery is in progress.
- Backend listens on port **3551**.

### Runtime configuration notes

- Backend configuration is based on `SyndicateClassic/backend/.env.example`; local runtime uses its own untracked `.env`.
- Example MongoDB URI: `mongodb://127.0.0.1:27028/project_tilted`.
- Matchmaker and game-server defaults in the example configuration are local addresses.
- Do not commit `.env`, `jwt.secret`, `tokens.json`, Discord tokens, webhook URLs, TLS private keys, or certificates.
- A Discord bot token is optional for core backend startup; logs showed the bot login being skipped when `DISCORD_TOKEN` was not set.

## 2A. Launcher backend discovery correction

- User confirmed the backend is installed and has `src/index.js` and `node_modules` at `%USERPROFILE%\\Documents\\Syndicate\\Syndicate-backend`; MongoDB responds on port 27028 and the backend API responds on port 3551.
- The launcher’s backend candidate list omitted this exact location, even though `dev/update-from-git.ps1` installs the backend there. This caused the generic “The local Syndicate backend didn't start” error before startup could proceed.
- Fixed `SyndicateBackend.BackendCandidates()` to include `Documents\\Syndicate\\Syndicate-backend`, and updated the missing-backend diagnostic. Node and MongoDB dependency lookup already supports the sibling `Documents\\Syndicate\\Dependencies` directory.
- Commit: `4f2456afe1ed64ac751341e108a888439a1f6353`.
- Next verification: successful launcher workflow, then confirm the launcher discovers this backend and starts the matchmaker on port 6969. The user's existing backend currently occupies port 3551; the launcher will replace it with its managed process once discovery succeeds.

## 3. Verified completed work

### Backend tests and build detection

- Added automated coverage for Fortnite 1.8.2 build detection and included it in the backend test command.
- Added automated coverage for Fortnite 1.7.2 build detection.
- Telemetry tests were adjusted to use a test relay rather than depending on an external relay.
- Last user-reported backend test result: **44 tests passed, 0 failed**. This result was reported after the 1.7.2 build-detection tests were added; rerun tests after later backend changes.

Relevant commits on `chapter-1-season-1-dev`:
- `6aa8cdf` — test coverage for Fortnite 1.8.2 build detection.
- `78db684` — include build compatibility tests in `npm test`.
- `6af1cf8` — telemetry test isolation fixes.
- `a10a061` — test coverage for Fortnite 1.7.2 build detection.

### Setup and launcher

- Added first-time Windows runtime setup script: `SyndicateClassic/dev/setup-syndicate.ps1`.
- Added `SyndicateClassic/SETUP SYNDICATE.cmd` as the setup entry point.
- Setup installs backend dependencies, creates the local runtime structure, and builds/installs the launcher.
- Fixed optional updater copying and robocopy exit-code handling. The separate missing compiled WPF UI resource is documented below; the launcher is not yet confirmed working.
- User confirmed the launcher build completed; subsequent runtime testing exposed the missing compiled WPF resource.

Relevant commits:
- `9132579` — build launcher from checked-out source.
- `f58c118` — install complete self-contained launcher output.
- `166841a` — first-time runtime setup.
- `03a7c6b` — Windows setup launcher.
- `d9162df` — backend startup shortcut.
- `a280759` — removed the explicit legacy WPF resource reference; this was later identified as incorrect and restored in `e86ec7f`.
- `9e451a8` — safely skip missing optional updater.
- `f6ff8f3` — treat successful robocopy results as success.

### Legacy launcher UI resource recovery

- The legacy launcher is recovered C# source, not a complete XAML authoring project. The file SyndicateClassic/launcher/launcher-source/SyndicateClassic/MainWindow.cs implements InitializeComponent() and loads /SyndicateLauncher;component/mainwindow.xaml, but the public repository contains no corresponding XAML/BAML file.
- The original source repository's RECOVERY-NOTES.txt explicitly states that the original XAML authoring source was not recovered and that the compiled SyndicateLauncher.g.resources was preserved byte-for-byte from Project-Syndicate-Runtime-2026-10-12.zip. The upstream project file embeds that exact resource.
- The resource binary is absent from both public repository trees. Recreating the modern root launcher's XAML is not a compatible substitute: it targets a different namespace, code-behind, and UI architecture.
- The development branch previously removed the explicit SyndicateLauncher.g.resources project entry; it has now been restored in commit e86ec7f. The build requires the binary before publish.
- SyndicateClassic/build-scripts/restore-launcher-ui-resource.ps1 uses a .NET 8 helper to extract the exact resource from a prior launcher DLL in Runtime/Backups, the current runtime launcher, or a supplied -WpfResourceAssembly path. If unavailable, it stops rather than installing a launcher with a missing window.
- The build script now runs the window-rendering self-test for development and public builds, not only public builds.
- Still required: recover the original resource from the user's preserved runtime backup or original runtime archive. A source-only GitHub checkout cannot reconstruct the byte-identical BAML resource by itself.

## 4. Season 1 compatibility facts and open questions

### Known build mappings

| Fortnite client | CL | Unreal Engine | Backend mapping |
|---|---:|---|---|
| 1.7.2 | 3700114 | 4.16 | Season 1, build 1.72 |
| 1.8.2 | 3741772 | 4.16 | Season 1, build 1.82 |
| 1.8 | 3724489 | Verify | Existing legacy mapping |

The backend build-detection tests cover the exact CLs and reject nearby invalid CL values.

### Investigate before declaring Season 1 fully working

- **Game-server encryption patch:** Erbium's `FindEncryptionPatch()` uses signatures to locate a patch. Startup can report that matchmaking is unsupported if the signature is not found. Confirm compatibility with 1.8.2 / CL 3741772.
- **Version API metadata:** `SyndicateClassic/backend/src/Routes/version.js` was observed returning static 18.30 metadata, while build detection recognizes 1.8.2. Determine what the 1.8.2 client expects from this endpoint and return accurate metadata without breaking other clients.
- **Main season configuration:** `.env.example` currently specifies `MAIN_SEASON=4`. Its actual runtime effect was not established. Trace all uses before changing it to Season 1.
- **Launcher availability labels:** The launcher lists multiple versions as available, but this is not proof that each version's backend and game-server paths work. Add accurate compatibility/status indicators.
- **Launcher game-server path:** Legacy launcher code expects Erbium at `Erbium-Quality-of-life-changes-main\\Erbium\\x64\\Release\\Erbium.dll`. Check and correct this path as part of integrating the reproducible build artifact.
- **Version-specific settings:** Keep build IDs, game-server binaries, backend behavior, and configuration separated by version as the multi-version system is designed.

## 5. Backend runtime observations

A user-run backend session successfully reported:
- Backend listening on port 3551.
- MongoDB connected.
- Discord bot login skipped because no token was configured.
- Legacy XMPP reported listening on port 7070.

Open questions:
- Documentation and code comments refer to legacy XMPP TCP/TLS and WebSocket ports including 7071 and 70, while the observed runtime log said 7070. Trace the actual listeners, forwarding, and client configuration; document the authoritative port mapping.
- TLS startup warned that `key.pem` and `cert.pem` were absent from `Runtime/Server/legacy-xmpp-tls`. Determine whether TLS is required for the intended 1.8.2 client and provide a safe local certificate-generation/setup path if needed. Do not copy private keys from the repository or use a shared embedded private key.
- Confirm the XMPP connection from the actual 1.8.2 client, not just that the backend process starts.

## 6. Erbium build and Windows Defender investigation

### Build workflow

A root GitHub Actions workflow now builds Erbium on a hosted Windows runner:

- Workflow: `.github/workflows/build-erbium.yml`
- Build: MSBuild, `Erbium.sln`, x64 Release.
- Build actions are pinned to commit hashes.
- Workflow checks that `Erbium.dll` exists and generates `build-info.txt` and `SHA256SUMS.txt`.
- Artifact name: `Erbium-x64-Release`.
- Artifact retention: 30 days.

Successful verified run:
- Run ID: `50724647051`
- Source commit: `c85540b4668cfba136445f4a23ab5599b7261936`
- Branch: `chapter-1-season-1-dev`
- Conclusion: success; build, manifest, checksum, and upload steps all succeeded.
- Artifact ID: `17404849571`

Recorded hashes from the successful run:
- `Erbium.dll`: `ef143dcf3523d448234937ccc430e42a4f5e33391c0ad577774981b3d50b2bf4`
- `Erbium.pdb`: `2b78bc0cb49ef4d641b5214a50cd29396c448c9951b6c778a879ffd8808ffcb3`
- GitHub artifact ZIP digest: `sha256:88e961fcd3c1330f947183ec844c2d403a54e6b8858eaa02acdad4266acab736`

The artifact's archive digest and the DLL/PDB hashes were independently checked against the workflow output. This confirms artifact integrity and provenance for that run; it does **not** prove the binary is benign.

### Defender detection

- Windows Defender reported `Trojan:Win32/Wacatac.B!ml` (threat ID 2147735505) against the Erbium build artifact.
- The user reported that the detection occurred after the artifact download completed; the user did not extract or execute the DLL.
- The user has observed that other similar private-server/game-server projects also experience Defender detections and considers a false positive likely.
- This is plausible: Erbium uses game-process memory scanning/patching and function hooks, which can resemble behaviors used by malware heuristics. The `!ml` suffix indicates a machine-learning classification.
- Similar detections in related projects are useful context, but do not independently establish that this specific binary is safe.
- Current assessment: **likely false positive is a working hypothesis, not a verified conclusion**.
- Do not recommend disabling Defender, restoring quarantined files, adding exclusions, or executing the artifact as a way to bypass the detection.
- If further confirmation is needed, submit the file to Microsoft for false-positive analysis using Microsoft's official submission process, following the user's security/privacy preferences. Do not upload private or sensitive files to public scanning services without consent.

Microsoft threat information supplied by the user:
https://www.microsoft.com/en-us/wdsi/threats/malware-encyclopedia-description?name=Trojan%3AWin32%2FWacatac.B!ml&threatid=2147735505

### Preliminary source review

Reviewed selected Erbium startup, finder, GUI, event, late-game, crash reporter, network driver, configuration, and Fortnite gameplay source files.

Observed expected game-server behavior:
- Scans and patches memory in the Fortnite game process.
- Uses MinHook for function hooking.
- Uses Windows memory APIs such as `VirtualProtect`, `VirtualAlloc`, and `ReadProcessMemory`.
- Starts a server GUI thread.
- Includes crash-reporting behavior that can suspend threads and terminate the game process after a fatal failure.
- Can call the local Syndicate backend at `127.0.0.1:3551`.
- Contains optional Discord webhook support; the default configured webhook URL is empty.

The reviewed files did not reveal an obvious unrelated downloader, credential-stealing path, browser-data collection, persistence mechanism, or remote injection into unrelated processes. This was a **preliminary, incomplete source review**, not a full security audit. It does not prove the compiled DLL is safe.

### Dependencies requiring provenance work

- Dear ImGui: source files are included; identify the exact upstream revision and preserve its license.
- MinHook: API header and precompiled `minhook.lib` are present. The project links the precompiled library. Identify its exact source revision and rebuild from audited source if practical.
- libcurl: included `curlver.h` identifies `7.85.0-DEV`; `libcurl.lib` is precompiled. Establish the exact source revision, build options, and linkage.
- zlib: `zlib.lib` is precompiled; establish its version and provenance.
- Record upstream URLs, release/tag or commit IDs, license files, build configuration, and hashes for every binary dependency.
- Prefer building dependencies from verified source rather than retaining unexplained precompiled libraries.

### Erbium 1.8.2 compatibility review

- `SDK/Offsets.h` explicitly maps Fortnite CL `3741772` to `FortniteVersion = 1.82`; its engine-version parser normalizes the UE version string, and the expected engine family for this client is UE 4.16.
- The SDK's early-build object/property layout branches include UE 4.16 handling and the pre-12.10 property offsets. This is encouraging compatibility evidence, but it is not proof that every game-function signature is valid for CL 3741772.
- `FindEncryptionPatch()` currently tries seven generic byte-pattern signatures. It has no explicit CL 3741772 / Fortnite 1.82 / UE 4.16 branch. The DLL only prints a warning when no pattern is found; it does not abort initialization. Therefore a server window appearing is not sufficient evidence that matchmaking is supported.
- `FindGameSessionPatch()` uses a generic string-reference path for `Gamephase Step: %s`, with a fallback byte pattern when the string is absent. Its result is optional at the call site. This also needs runtime/build-specific validation.
- The launcher starts the game host, injects Erbium, and waits for the ready marker under `Runtime/Server`. The intended DLL location is `Runtime/Server/Erbium.dll`.
- **Not yet verified:** whether the encryption-patch signature matches the actual Fortnite 1.8.2 executable, whether all startup hooks resolve, and whether the host can accept a matchmaking connection.
- Startup diagnostics now report the detected Fortnite and Unreal Engine versions, plus whether the game-session, TickFlush, InitListen, CreateNetDriver, and GetNetMode finders returned an address. These are presence checks only: a found address is not proof that the signature points to the correct function on CL 3741772.
- The encryption finder still reports whether one of its seven generic patterns matched. Its patch behavior and candidate patterns remain unchanged pending evidence from the exact 1.8.2 executable.
- `SDK::Init()` now validates that an engine-version accessor and a parseable engine/build string were found. It rejects missing/invalid/unknown build information before later SDK initialization and hook setup continue.
- Added null-result guards to the early-build `FindGetNetMode`, `FindInitListen`, and `FindTickFlush` string-reference paths so a missing reference returns an unavailable result instead of scanning from a null address.
- Expected new log examples:
  - `[Syndicate] Detected Fortnite 1.82 / Unreal Engine 4.16`
  - `[Syndicate] Finder diagnostics (address found only): GameSessionPatch=found TickFlush=found InitListen=found CreateNetDriver=found GetNetMode=found`
  - `[Syndicate] Encryption patch signature found; matchmaking patch will be applied.`
  - Or `[Syndicate] Encryption patch signature NOT found; matchmaking is unavailable on this build.`
- These changes are source-reviewed only so far. The updated C++ source still needs a successful hosted build; no new DLL has been runtime-tested.
- Next validation: compare the finder results with the exact legally obtained 1.8.2 executable and confirm function identity before changing any signature or patch byte.

### Launcher integration update

- The launcher now looks for the Erbium DLL at `Runtime/Server/Erbium.dll` first. This matches the stable runtime location for the GitHub Actions x64 Release artifact.
- The old `Erbium-Quality-of-life-changes-main/Erbium/x64/Release/Erbium.dll` path remains as a compatibility fallback for existing standalone installs.
- If neither file exists, the launcher error now names the expected runtime location.
- The launcher still injects Erbium into the locally started Fortnite host process and waits for its readiness marker; changing the file path does not itself prove the DLL supports Fortnite 1.8.2.
- **Not yet runtime-tested:** no DLL was executed as part of this source change.

### Modern launcher runtime bundle audit (2026-12-20)

- The modern launcher build fails with "The launcher file bundle is incomplete" because `RuntimeBundle.Required` requires seven DLLs plus 10.40 runtime files, while the clean public source checkout contains only `Runtime/dlls/manifest.json`, not the binary files. The project embeds the Runtime folder at build time, so rebuilding from a source-only checkout cannot manufacture those missing files.
- The upstream README explicitly says a separate dev-kit ZIP is required for a first-time developer setup; it contains the prebuilt launcher and Runtime files omitted from Git. The source-only checkout is therefore not a complete runtime distribution.
- Current `GameLauncher` code has a narrower actual launch path for Chapter 1 builds: Erbium is injected into the host, and Cobalt is injected into the player. The 10.40-only client initialization loads `console.dll` and `SyndicateConsoleRecovery.dll`; the static `ModuleStartup.RequiredModules` list nevertheless requires `memory.dll`, `console.dll`, `Syndicate1040.dll`, and `SyndicateConsoleRecovery.dll` for every build. This is an over-broad global requirement and should become version-specific.
- Erbium has a successful hosted Windows build workflow on this branch (run `50724647051`); this proves compilation and artifact provenance, not runtime safety or 1.8.2 compatibility. The earlier Defender detection remains documented above.
- Cobalt has an upstream source project at https://github.com/Milxnor/Cobalt, licensed BSD-3-Clause. Its checked-in `settings.h` defaults to HTTP on `127.0.0.1:3551` and `ECobaltUsage::Private`, matching the local backend configuration. The upstream project builds `Cobalt.dll` from `Cobalt.sln` (x64 Release) and requires NuGet package Detours 4.0.1 plus its vendored MinHook dependency. Pin the upstream commit before adding it to CI; do not download or trust an unverified prebuilt DLL.
- The current manifest's Cobalt hash is `004e13e13d13f9b34936031e9b6cb082664580ec5a6b1f8aca0ea41c43daa6aa`. A public static-analysis record reports the same hash for a file named `cobalt.dll`; this is a hash correlation only, not provenance or a safety verdict.
- `SyndicateMenu.dll` has source in the repository and is optional for the basic Season 1 launch (loaded only when the menu/crosshair feature is enabled); it can be built separately with the hosted Windows toolchain.
- The source repository does not provide source for the legacy `memory.dll` or `console.dll` binaries. They should not block the initial 1.8.2 path if version-specific validation is implemented correctly. `Syndicate1040.dll` and `SyndicateConsoleRecovery.dll` are built from the 10.40-only `ServerAndConsole` project and should not be required for 1.8.2.
- Next implementation steps: (1) make runtime completeness and module hash checks version-aware, with Season 1 requiring Erbium and Cobalt only plus optional menu; (2) add a pinned-source GitHub Actions build for Cobalt; (3) assemble a Season 1 runtime artifact from verified build outputs and the existing backend runtime files; (4) keep 10.40 modules in a separate profile/package.

### Hosted launcher build follow-up (2026-12-21)

- Run `50732526337` compiled Cobalt, Erbium, and SyndicateMenu and assembled the Season 1 runtime successfully. It failed at the WPF launcher build because Obfuscar exited before creating `obf/SyndicateLauncher.dll`; publishing and artifact upload were correctly skipped.
- The initial tool restore succeeded. The existing Obfuscar configuration hard-coded a Windows Desktop runtime folder (`Microsoft.WindowsDesktop.App/8.0.32`), which is not portable across hosted runner images. The build now uses `Launcher/build-obfuscate-launcher.ps1` to locate the installed Windows Desktop runtime, generate an absolute-path Obfuscar configuration, restore the pinned local tool from `Launcher/.config/dotnet-tools.json`, and require the obfuscated DLL before allowing Release packaging.
- A new hosted workflow run is required to verify this correction. No launcher artifact is available from run `50732526337`.

### Season 1 runtime packaging implementation (2026-12-20)

- `ModuleStartup.RequiredModulesFor(version, includeMenu)` now describes the actual launch path. Chapter 1 builds require `Erbium.dll` and `cobalt.dll`; the 10.40 path additionally requires `console.dll` and `SyndicateConsoleRecovery.dll`; `SyndicateMenu.dll` is optional. The old global list incorrectly required `memory.dll`, `Syndicate1040.dll`, the 10.40 console modules, and the menu for every build.
- `RuntimeBundle` completeness now checks only the Season 1 core files and manifest. Build-specific module hashes are validated after the selected Fortnite version is known. This removes unrelated 10.40 backend files and binaries from the initial Season 1 bundle gate.
- Added `.github/workflows/build-season1-launcher.yml`. It checks out Cobalt at pinned commit `0227571f530e701af8837f4b66de3665ae64c152`, verifies its local-backend settings (`127.0.0.1:3551`, Private mode), builds Cobalt, Erbium and SyndicateMenu on a hosted Windows runner, creates a fresh SHA-256 manifest, runs WPF/runtime-bundle tests, and packages a self-contained launcher with provenance and licenses. No DLLs are committed to Git.
- Cobalt's build output is `external/Cobalt/x64/Release/Cobalt.dll` (not `external/Cobalt/Cobalt/x64/Release/Cobalt.dll`). The first packaging run found this path error after Cobalt and Erbium had compiled; the workflow path was corrected.
- Runtime recovery now watches only the Season 1 core files and manifest. It restores files that are genuinely absent, but reports antivirus-blocked files without copying them back or adding Defender exclusions. The silent startup exclusion setting and automatic exclusion call were removed.
- CI follow-up: run `50732135974` successfully built Cobalt, Erbium and SyndicateMenu and assembled the runtime, but its WPF test build stopped because the local Obfuscar tool manifest had not been restored. The workflow now runs `dotnet tool restore` from `Launcher` and keeps the normal Release obfuscation guard enabled; it no longer bypasses that guard with a dev-build flag. Follow-up run `50732526337` is pending verification.
- The hosted build creates a candidate package; successful compilation and WPF tests do not prove that Cobalt's hooks or Erbium's compatibility finders work in a real Fortnite 1.8.2 session. In-game validation remains outstanding.

### 2026-12-21 — Separate launcher tests from Release obfuscation

- Run `50734259229` confirmed Cobalt, Erbium, SyndicateMenu, and Season 1 runtime assembly all succeeded. The failure occurred during the WPF test project's launcher ProjectReference build, before the dedicated publish step.
- The WPF test project does not need an obfuscated launcher assembly to exercise its tests. Added the `SkipObfuscation` MSBuild property to the launcher obfuscation target and set it only on the WPF test project's ProjectReference.
- The actual `dotnet publish -c Release` step does not set this property, so Release packaging still runs Obfuscar and still fails closed if the obfuscated assembly is missing.
- Commits: `bb4d5cd` (add scoped skip property) and `049faa8` (set it for WPF test reference).
- Verification pending: hosted run must pass WPF tests, then independently complete Release obfuscation, publish, checksum generation, and artifact upload. No package is available yet.

## 7. Feature work and future improvements

### Initial milestone: reliable Season 1

- [ ] Verify backend startup and MongoDB connection from a clean setup.
- [ ] Verify 1.8.2 client build detection end-to-end.
- [ ] Verify XMPP/TLS connectivity with the actual client.
- [ ] Verify launcher starts the correct 1.8.2 client and matching Erbium server.
- [ ] Verify encryption patch and matchmaking support on 1.8.2.
- [ ] Verify login, lobby, matchmaking, and joining a match.
- [ ] Verify an actual playable match, including map loading, player spawning, inventory, weapons, storm, and match end.
- [ ] Record each confirmed working feature and known limitation here.

### Multi-version support

- [ ] Design a central version registry with explicit supported / experimental / unavailable status.
- [ ] Store per-version client build/CL, Unreal version, game-server binary path, backend compatibility, and required settings.
- [ ] Ensure selecting one version cannot accidentally use another version's offsets, patches, assets, or configuration.
- [ ] Add automated tests for every supported version and reject unknown build identifiers safely.
- [ ] Do not mark versions supported until their full launch and gameplay paths have been tested.

### Quality, diagnostics, and maintenance

- [ ] Add clear startup diagnostics for missing dependencies, wrong client build, failed signatures, and port conflicts.
- [ ] Improve launcher status text so "listed" and "tested/working" are not conflated.
- [ ] Keep backend tests deterministic and avoid unnecessary external network dependencies.
- [ ] Add regression tests whenever a bug is fixed.
- [ ] Document required ports and local firewall behavior.
- [ ] Review third-party licenses and dependency versions.
- [ ] Keep build manifests and checksums for release artifacts.

## 8. Change log

### 2026-12-20 — Recover legacy launcher WPF resource

- `e86ec7f` — restored the explicit embedded-resource reference required by the recovered legacy launcher.
- `3e9746f` and `5baf5eb` — build script now restores the missing UI resource from an existing runtime assembly when available and runs the window-rendering self-test for development and public builds.
- `a477263` and `227b1f7` — added a .NET 8 resource extraction helper compatible with Windows PowerShell 5.1.
- The upstream recovery notes confirm that the XAML authoring source was not recovered; the original compiled UI resource was preserved separately from the original runtime ZIP. The resource binary is still absent from both public repository trees.
- **Not yet verified:** the user's runtime backup has not yet been checked for the original resource; no new launcher build has been run with the recovered resource.


### 2026-12-20 — Harden Season 1 startup diagnostics

- `dc63390` — SDK version detection now validates the engine-version accessor, build-string structure, and parsed version values before continuing initialization.
- `9007080` — Early-build GetNetMode, InitListen, and TickFlush finder paths now handle missing string references without dereferencing null addresses.
- `28e2323` — Erbium logs presence/absence for GameSessionPatch, TickFlush, InitListen, CreateNetDriver, and GetNetMode. Existing encryption-patch behavior is unchanged.
- `8c9653b` — Network finder diagnostics now reject incomplete GetNetMode call-site and CreateNetDriver prologue matches rather than reporting partial pattern hits as resolved functions.
- `d08576d` and `7c0de20` — Malformed build-number parsing is handled safely and the required standard exception declaration is included.
- Verification status: source changes committed to `chapter-1-season-1-dev`; hosted compilation and runtime signature validation are pending.

Add newest entries first. Include date, commit, what changed, and how it was verified.

### 2026-12-21 — Reproducible Erbium build provenance

- Added pinned GitHub Actions dependencies, read-only repository permission, build manifest, and SHA-256 output.
- Successful run: `50724647051`, source commit `c85540b`.
- Verified artifact metadata and file hashes against the workflow output.
- No local execution of the DLL was performed.

### 2026-12-20 — Initial Season 1 setup and test baseline

- Backend build-detection tests cover 1.8.2 and 1.7.2.
- User reported 44 backend tests passing.
- MongoDB and backend were confirmed running locally; launcher built and launched successfully.
- Legacy XMPP TLS warning and observed port discrepancy remain open investigations.


- The launcher now looks for the Erbium DLL at `Runtime/Server/Erbium.dll` first. This matches the stable runtime location for the GitHub Actions x64 Release artifact.
- The old `Erbium-Quality-of-life-changes-main/Erbium/x64/Release/Erbium.dll` path remains as a compatibility fallback for existing standalone installs.
- If neither file exists, the launcher error now names the expected runtime location.
- The launcher still injects Erbium into the locally started Fortnite host process and waits for its readiness marker; changing the file path does not itself prove the DLL supports Fortnite 1.8.2.
- **Not yet runtime-tested:** no DLL was executed as part of this source change.

## 7. Feature work and future improvements

### Initial milestone: reliable Season 1

- [ ] Verify backend startup and MongoDB connection from a clean setup.
- [ ] Verify 1.8.2 client build detection end-to-end.
- [ ] Verify XMPP/TLS connectivity with the actual client.
- [ ] Verify launcher starts the correct 1.8.2 client and matching Erbium server.
- [ ] Verify encryption patch and matchmaking support on 1.8.2.
- [ ] Verify login, lobby, matchmaking, and joining a match.
- [ ] Verify an actual playable match, including map loading, player spawning, inventory, weapons, storm, and match end.
- [ ] Record each confirmed working feature and known limitation here.

### Multi-version support

- [ ] Design a central version registry with explicit supported / experimental / unavailable status.
- [ ] Store per-version client build/CL, Unreal version, game-server binary path, backend compatibility, and required settings.
- [ ] Ensure selecting one version cannot accidentally use another version's offsets, patches, assets, or configuration.
- [ ] Add automated tests for every supported version and reject unknown build identifiers safely.
- [ ] Do not mark versions supported until their full launch and gameplay paths have been tested.

### Quality, diagnostics, and maintenance

- [ ] Add clear startup diagnostics for missing dependencies, wrong client build, failed signatures, and port conflicts.
- [ ] Improve launcher status text so "listed" and "tested/working" are not conflated.
- [ ] Keep backend tests deterministic and avoid unnecessary external network dependencies.
- [ ] Add regression tests whenever a bug is fixed.
- [ ] Document required ports and local firewall behavior.
- [ ] Review third-party licenses and dependency versions.
- [ ] Keep build manifests and checksums for release artifacts.

## 8. Change log

Add newest entries first. Include date, commit, what changed, and how it was verified.

### 2026-12-21 — Reproducible Erbium build provenance

- Added pinned GitHub Actions dependencies, read-only repository permission, build manifest, and SHA-256 output.
- Successful run: `50724647051`, source commit `c85540b`.
- Verified artifact metadata and file hashes against the workflow output.
- No local execution of the DLL was performed.

### 2026-12-20 — Initial Season 1 setup and test baseline

- Backend build-detection tests cover 1.8.2 and 1.7.2.
- User reported 44 backend tests passing.
- MongoDB and backend were confirmed running locally; launcher built and launched successfully.
- Legacy XMPP TLS warning and observed port discrepancy remain open investigations.

### 2026-12-21 — Obfuscar WPF reference resolution

- Run `50733125995` confirmed that Cobalt, Erbium, SyndicateMenu, and Season 1 runtime assembly all succeed; launcher WPF tests fail because Obfuscar does not produce the obfuscated launcher assembly.
- The previous helper supplied the shared Windows Desktop runtime folder through `ExtraFrameworkFolders`. Obfuscar needs compile-time reference assemblies to resolve WPF framework dependencies.
- Updated `Launcher/build-obfuscate-launcher.ps1` to locate the installed .NET 8 `Microsoft.NETCore.App.Ref` and `Microsoft.WindowsDesktop.App.Ref` packs and add their `ref/net8.0` directories, plus the launcher output directory, as explicit `AssemblySearchPath` entries.
- Obfuscar now runs with diagnostic verbosity and writes its complete output to `obfuscar.log` for actionable failures.
- Verification pending: the next hosted Windows workflow run must confirm WPF tests, obfuscation, publish, and artifact upload.


### 2026-12-21 — Obfuscar command-line correction

- Run `50733628832` confirmed all native modules and the Season 1 runtime assembly succeed, but the launcher test build still failed during Obfuscar.
- The helper had passed `-v:diag` to Obfuscar. The pinned Obfuscar 2.2.38 console accepts the configuration-file path as its command argument; the unsupported verbosity switch was removed.
- The MSBuild target now invokes PowerShell 7 explicitly and no longer suppresses the helper's failure with `ContinueOnError`, so any subsequent error will be visible in the Actions log.
- Verification pending: the new hosted Windows run must complete obfuscation, WPF tests, publishing, and artifact upload.


### WPF test label mismatch (2026-12-21)

- The Season 1 launcher workflow successfully built Cobalt, Erbium, and SyndicateMenu and assembled the runtime DLL manifest.
- The WPF test then failed because its offscreen UI test searched for a `TextBlock` with the exact text `Bot difficulty`, while the current launcher XAML labels that section `Difficulty`.
- Updated the test selector to match the actual XAML label. This is a test/UI drift fix; it does not change launcher behavior or establish game compatibility.


### Season 1 compatibility audit and batch fixes (2026-12-21)

Audit scope: compatibility-sensitive first-party paths for the 1.8.2 target — modern WPF launcher, WPF test harness, backend build detection/routes/matchmaker, Erbium SDK version mapping, pinned Cobalt configuration, SyndicateMenu SDK initialization, and the hosted build workflow. Vendored libraries and the unrelated 10.40 `ServerAndConsole` implementation were not treated as Season 1 code.

Run #18 (`50802197013`) built Cobalt, Erbium, and SyndicateMenu and assembled the runtime manifest successfully. It failed in the WPF test because the test selected the navigation-pane ScrollViewer, then attempted to transform the Difficulty label (which belongs to the separate content ScrollViewer) to that unrelated visual. The test now finds the label's actual ScrollViewer ancestor.

The audit found and corrected these packaging/test mismatches:

- The Season 1 package previously inherited the general launcher's wider build allow-list even though its runtime manifest contains only Erbium, Cobalt, and the optional Syndicate menu. A compile-time `SyndicateSeason1Only` package setting now restricts this artifact to Fortnite `1.8.2` / CL `3741772`.
- Season 1 build validation now requires the exact CL, not just a version string.
- WPF tests now exercise the Season 1 package policy and reject 1.8 / 10.40 as unbundled builds.
- The backend example XMPP port was stale (`70`); the main XMPP WebSocket listener is configured on `7070`, while port `70` is the local relay and the legacy TLS adapter listens on `7071`. Updated `.env.example` to `XMPP_PORT=7070`.
- The release-mode missing-backend error incorrectly told users to reinstall a ZIP that does not contain the backend and to add antivirus exclusions. It now points to the repository setup/dev-kit installation and accurately describes what the launcher package contains.
- The Season 1 workflow now triggers when backend or SyndicateMenu sources change, not only when launcher/Erbium files change.

Compatibility checks that currently align for the target build:

- Build detection maps CL `3741772` to `1.8.2`; Erbium's SDK maps that CL to Fortnite version `1.82`.
- Backend `clientBuild()` recognizes the Season 1 user-agent markers, and the matchmaker allow-list includes `1.8.2`.
- Cobalt is pinned to `0227571f530e701af8837f4b66de3665ae64c152` and its settings are checked by CI for local HTTP `127.0.0.1:3551` and Private mode.
- SyndicateMenu discovers game offsets through runtime reflection rather than requiring the 10.40 offsets table; its menu remains optional for the initial launch path.

Known blockers / verification items — not silently treated as fixed:

- Legacy XMPP for 1.8.x requires TLS. The modern launcher now generates a per-user key/certificate pair in `%LOCALAPPDATA%/SyndicateLauncher/LegacyXmppTls`, passes the directory to the backend, and patches the matching certificate trust slot in supported game executables while preserving a `.tilted-original` backup. The backend still has a manual-start fallback under `Runtime/Server/legacy-xmpp-tls`; a missing-pair warning in a manually started backend remains expected until that fallback is populated. The automated WPF test validates certificate generation and fixed-size DER output, but actual 1.8.2 TLS negotiation and login are not yet verified in-game.
- `SyndicateClassic/backend/src/Routes/version.js` still returns static `18.30` version metadata. It may be inherited compatibility behavior, but it does not match a 1.8.2 client and needs client-request evidence before changing.
- Erbium's generic encryption patch discovery has no explicit CL-3741772 branch. A successful compile does not prove that the encryption hook, lobby login, matchmaking, or gameplay works on the 1.8.2 executable.
- The broader backend allow-list intentionally includes versions that this Season 1 package does not ship modules for. This artifact now rejects those builds; future multi-version packages need their own module manifests and explicit support policy.

No workflow has been rerun after this batch. The next build should be run once after the remaining TLS/version-path review, rather than treating each failed build as a new code-review cycle.


### Additional audit follow-up

- Corrected the backend README: the modern launcher already contains `LegacyXmppTrust`, creates a per-user certificate/key pair, supplies the directory to the backend, and patches the matching trust slot in the selected legacy game executable. The remaining verification is an actual Fortnite 1.8.2 login and XMPP session, not certificate provisioning.
- Added `ole32.lib` to the standalone Erbium telemetry regression-test link command in CI; the test uses Windows COM GUID functionality.
- The standalone C++ validation cases are extracted gameplay-rule tests with mock engine types. They are useful regression checks but are not a live game-server integration test.


### 2026-12-21 — Consolidated Season 1 audit: Erbium sustain-test boundary corrections

- Workflow run #33 (50804949005) passed all 44 backend regression tests and failed in the standalone Erbium sustain-rule test. All earlier Erbium validation executables in that job passed.
- The two failures were stale test boundaries, not compiler or runtime failures: the zone-slack test expected a 4-second slack to yield less than 3 seconds even though current tuning subtracts a 1-second safety margin (result: exactly 3 seconds); the open/no-box case used a 2,500-unit enemy distance even though the production rule limits the no-cover quick-use window only below 2,000 units.
- Updated Validation/sustain-test.cpp to use unambiguous cases: 3.5 seconds of zone slack (3.5 - 1.0 = 2.5 seconds) and 1,800 units for the no-cover opponent-distance limit.
- Commit: 7c462bb1a0130c1a75872bd26afd594d628cf69d on chapter-1-season-1-dev.
- Verification: source-level boundary review against BotSustain.h. The consolidated workflow has not yet been rerun; do not treat this as a passing test until CI executes it.

### Consolidated audit scope and next checks

- Review the complete Season 1 execution chain as one system: launcher selection and build validation -> per-user XMPP TLS setup -> backend route/XMPP/matchmaker configuration -> Cobalt injection -> Erbium startup and network patch discovery -> runtime DLL manifest and package publishing.
- Compare every version/CL, port, module filename, directory, environment variable, and launch argument at both ends of each boundary.
- Run regression suites only after the source sweep and corrections are grouped. A clean CI build proves build/package consistency, not real Fortnite 1.8.2 protocol or gameplay compatibility.
- Exclude unrelated 10.40 SDK code and vendored dependencies from Season 1 claims unless a concrete dependency is identified.

### 2026-12-21 — Consolidated audit: XMPP certificate sizing and direct-play socket parsing

- Workflow run #34 passed backend regression tests, Erbium gameplay-rule tests, Cobalt/Erbium/SyndicateMenu native builds, and runtime assembly. Launcher WPF tests failed because `LegacyXmppTrust.GeneratePair` produced a 1,109-byte certificate while the Fortnite trust slot is fixed at 1,144 bytes.
- Added a deterministic, non-critical private certificate extension to the generated per-user certificate to pad the DER encoding to the required slot size. The extension OID is `1.3.6.1.4.1.57264.1.1`; its value is 19 bytes. DER sizing calculation: 10-byte OID content + DER tags/lengths + 19-byte OCTET STRING = 35 bytes, filling the observed 35-byte gap. The existing exact-length validation remains in place; CI must verify the generated certificate is exactly 1,144 bytes.
- Audit also found a direct-play TCP authentication parsing mismatch: `SYNDICATE ` is 10 characters, but the server used `line.slice(7)`, causing the parsed key to begin with `ATE `. Replaced the magic offset with `line.slice('SYNDICATE '.length)` via a pure exported parser and added a regression test to the backend suite.
- Commits: `8c6cc6b` (initial certificate padding), `356b15c` (correct DER padding length), `b2dd074` (direct-play socket parser), `07d1e93` (parser tests), and `73e3c2b` (test suite registration).
- These fixes are source changes, not yet validated by a new CI run. Do not infer successful legacy TLS negotiation, direct-play connectivity, or actual Fortnite gameplay from the source-level correction.

### Remaining consolidated audit checks

- Confirm certificate generation and embedded trust replacement work on a real 1.8.2 executable, including repeat runs and backup behavior.
- Trace actual matchmaking allocation and Erbium game-server readiness through to client travel; compile and unit tests do not validate the UE4.16 network protocol.
- Verify launcher extraction and runtime directory paths against packaged backend files and all module startup checks.
- Review Cobalt injection assumptions and Erbium's 3741772-specific pattern discovery against the target executable before claiming compatibility.

### 2026-12-21 — Consolidated matchmaking handoff audit follow-up

- Run #39 exposed a malformed direct-play test fixture: the test supplied two literal backslashes followed by n, not a newline. Corrected the fixture to send a real newline; the parser already trims the line ending correctly. Commit: 819ea1c.
- Traced the local launch-to-matchmaking state handoff. The launcher writes active-build.json and server.json under the backend's Runtime/Server; the matchmaker reads the same runtime directory, checks the matching build/mode, validates the server PID and occupancy freshness, and then checks the ready marker named by server.json. The launcher publishes the matching Port and Ready fields when starting/promoting a host.
- Found and corrected a remote-host port mismatch: the LAN bridge previously omitted its active game port, and a joining client's session response always advertised port 7777. That is incorrect when fast queue promotes the host running on 7778. The bridge now returns the host's active port, remote playlist tickets retain it, and the session response uses that port. Commits: 0d61ede, 271aecc, 6a2580a.
- The local matchmaking path remains internally aligned at backend API 3551, matchmaker WebSocket 6969, LAN bridge 3552, and game-server ports 7777/7778. This is a source/configuration audit, not a real network or client test.
- Remaining protocol blocker: src/Routes/version.js still advertises static Fortnite 18.30 metadata. Do not change it without evidence from requests made by the actual 1.8.2 client.
- Verification: the corrected backend test suite and all downstream native/WPF/obfuscation/package steps must pass in the next consolidated hosted workflow run. No artifact is approved for local testing until that run completes successfully.


- Added focused regression coverage for remote ticket port retention and invalid game-port rejection. The suite is registered in npm test. Commits: 8d024e2 (IPv4 validation correction), 4e1ca52 (remote port tests), a8b11e5 (test registration). The latest full hosted run must execute these tests before the package is cleared for local testing.


- Consolidated run #46 passed the complete backend suite (including direct-play and remote-port regression coverage), Erbium gameplay-rule tests, Cobalt build, Erbium build, SyndicateMenu build, and runtime assembly. WPF tests then caught the generated legacy XMPP certificate at 1,146 bytes rather than the required 1,144. Corrected the custom noncritical padding extension from 19 to 17 payload bytes; the next run must confirm the resulting DER length before package publication. Commit: aaf7289.


### Erbium 1.8.2 compatibility audit (source-level)

- SDK changelist detection explicitly maps CL 3741772 to FortniteVersion 1.82. The server initialization path resolves and logs the detected Fortnite/Unreal version before installing hooks.
- Erbium's listener uses the configured FConfiguration::Port for the FURL and disables fallback port attempts when the NetDriver exposes MaxPortCountToTry. This supports the backend/launcher port alignment already documented.
- The matchmaking encryption patch finder currently tries a sequence of generic byte signatures; it does not have a dedicated CL-3741772 signature or a CL-specific validation test. If no signature matches, Erbium logs that matchmaking is unavailable but continues initialization. Therefore native compilation and source-level detection do not prove 1.8.2 network compatibility. The next real-client test must confirm the signature-found log and successful beacon/session handoff before matchmaking is treated as working.
- The 1.8.2 binary is not present in the repository or available to this hosted build, so the signature cannot responsibly be guessed or rewritten from source alone. Keep this as an explicit compatibility gate rather than introducing an unverified pattern.

### Latest local backend startup verification (2026-12-21)

- User ran `npm install` in `SyndicateClassic/backend`; dependencies installed successfully. npm reported 70 dependency vulnerabilities (12 low, 22 moderate, 21 high, 15 critical) and an unapproved optional install script for bcrypt. Do not run `npm audit fix --force` blindly; review dependency changes separately.
- User launched the actual JavaScript entry point with `node ./src/index.js`. Verified runtime output: backend listening on port 3551, XMPP listening on port 7070, and MongoDB connected. Discord login was correctly skipped because `DISCORD_TOKEN` is unset.
- The package's previous `start` and `prod` scripts incorrectly targeted a nonexistent `build/index.js`. Corrected both to launch `src/index.js`, which is the actual source entry point. No TypeScript compilation step is required for this JavaScript backend.
- The warning about missing `key.pem`/`cert.pem` in `Runtime/Server/legacy-xmpp-tls` remains an open TLS/client-compatibility check; backend startup itself succeeded.


### 2026-12-21 — OneDrive Documents path discovery correction

- The launcher originally used only `Environment.SpecialFolder.MyDocuments` to locate the backend. On the user's Windows installation this resolves to `C:\\Users\\glxci\\OneDrive\\Documents`.
- The backend's previously verified installation is instead under the conventional profile path `C:\\Users\\glxci\\Documents\\Syndicate\\Syndicate-backend`. A fresh PowerShell check confirmed the OneDrive candidate does not exist, while MongoDB is already listening on port 27028.
- Updated `SyndicateBackend.BackendCandidates()` to check both `%USERPROFILE%\\Documents\\Syndicate\\Syndicate-backend` and the redirected My Documents location. This directly addresses the mismatch; the launcher was closed during the diagnostic, which does not affect the result.
- Next verification: run the full Season 1 launcher workflow, then test whether the launcher discovers the backend and starts the matchmaker on port 6969. Do not treat this source correction as verified until the packaged launcher is tested.


### 2026-12-21 — Local service-routing audit

- Reviewed the pinned Cobalt source at `0227571f530e701af8837f4b66de3665ae64c152`. Cobalt hooks Fortnite's libcurl URL setup, logs the original hostname, and in `ECobaltUsage::Private` rewrites supported Epic service domains to `http://127.0.0.1:3551`. Therefore an Epic hostname printed in the Cobalt console is the pre-rewrite URL, not evidence that the request was sent to Epic.
- The pinned Cobalt routing suffixes include `ol.epicgames.com`, `epicgames.dev`, `ol.epicgames.net`, `.akamaized.net`, `on.epicgames.com`, and `game-social.epicgames.com` (plus additional service domains). This covers the Epic hostnames seen in the supplied Fortnite log, including account, Fortnite public service, and datarouter subdomains under `ol.epicgames.com`.
- Cobalt's hook is for libcurl HTTP requests; it is not the XMPP transport. Season 1 XMPP is separately routed by the build-aware `cloudTextForClient` transformer. For Fortnite 1.8.2 it changes the effective `DefaultEngine.ini` to loopback `127.0.0.1:7071`, TLS enabled, WebSockets disabled, and plain-text SASL authentication inside TLS. The raw TLS adapter on 7071 forwards through the local relay on 70 to the XMPP WebSocket service on 7070.
- Matchmaking is separately configured with `MATCHMAKER_IP=127.0.0.1:6969`; the session response advertises the local configured game-server address (normally `127.0.0.1:7777`). Those paths do not depend on Cobalt's HTTP rewrite.
- The base `DefaultEngine.ini` values (443 in the backend source and 80 in the packaged runtime copy) are overridden for 1.8.2 by `cloudTextForClient`; they are not the effective Season 1 XMPP port. Do not change those base values as a supposed 1.8.2 fix.
- The existing `syndicateLobbyTransport.test.js` already asserts the Season 1 local TLS configuration but was missing from the backend `npm test` command. Added it to the CI test command and added workflow assertions for the pinned Cobalt routing suffixes and Private-mode local rewrite.
- Remaining runtime validation: verify the new backend diagnostics on a fresh 1.8.2 launch show TLS negotiation, encrypted transport, SASL auth, and successful XMPP login. Source routing is configured locally, but this does not yet prove every request in the live client is redirected or that XMPP authentication succeeds.
