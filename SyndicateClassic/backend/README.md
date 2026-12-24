# Syndicate backend (Syndicate)

This is the Syndicate Node backend used by the Syndicate launcher for local accounts,
profiles, lockers, matchmaking and the Chapter 1 match server.

## Run it

1. Copy `.env.example` to `.env` and adjust the ports/IPs if needed.
2. Install dependencies:

   ```powershell
   npm install
   ```

3. Start it:

   ```powershell
   npm start
   ```

The launcher looks for this folder as `Syndicate-backend` (with `src/index.js`,
`package.json` and `node_modules`). The live install uses
`Documents\Syndicate\Syndicate-backend`.

## Supported builds

The backend build detector and matchmaker currently recognize:

- Chapter 1: `1.7.2`, `1.8`, `1.8.2`, `1.11`, `2.5`, `3.5.1`, `4.5`, `5.10`,
  `6.20`, `7.40`, `8.50`, `9.40`, `10.31`, `10.40`.
- Chapter 2: `11.00`, `12.50`.
- Dev Kit only: `19.00`.

The modern Season 1 launcher package is intentionally narrower: it accepts only
Fortnite `1.8.2` / CL `3741772`, because that package contains only the Season 1
Erbium/Cobalt runtime modules. The backend's wider allow-list is not a promise that
every launcher package can launch every listed version.

`10.40` is mapped to Season 10 everywhere the backend maps a build to a season
(Battle Pass, store, arena, STW heroes, custom maps, lobby/runtime options).

## Not in git

Project rules keep these out of the repository:

- `node_modules/` — run `npm install`.
- `.env`, `jwt.secret`, `tokens.json` — local secrets.
- Built binaries (`Erbium.dll`, `cobalt.dll`, `TiltedClient.dll`,
  `TiltedPadAssist.dll`) — ship them in GitHub Releases.

The source for the game server, client mods and pad assist is in
`SyndicateClassic/game-server` and `SyndicateClassic/launcher/launcher-source`.


## Legacy XMPP for Pre-season / Season 1

The backend's main XMPP WebSocket listener uses port `7070`; the local social relay
uses port `70`, and the legacy TCP/TLS adapter listens on `7071` and forwards to
that relay. The example `.env` therefore uses `XMPP_PORT=7070`.

Fortnite `1.7.2` / `1.8.x` requires the legacy TLS adapter to complete XMPP login.
The backend expects `key.pem` and `cert.pem` under
`Runtime/Server/legacy-xmpp-tls`. These files are deliberately not committed.
The modern launcher now generates a per-user certificate/key pair under
`%LOCALAPPDATA%/SyndicateLauncher/LegacyXmppTls`, passes that directory to the
backend, and replaces the matching legacy trust-root slot in supported game
executables after retaining a `.tilted-original` backup. The private key is not
committed or shared. The WPF regression suite validates certificate generation and
its fixed-size trust slot; actual 1.8.2 TLS login, friends, invites, and ready-up
still require an in-game test.
