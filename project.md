# Heico — Project Documentation

| | |
|---|---|
| Document | Heico project documentation (management plan, requirements, architecture, design, protocol, test and configuration management) |
| Version | 1.0 |
| Date | 2026-12-04 |
| Status | Living document; the code on branch `dev` is the source of truth when they disagree |
| Repository | `Heico.sln` — `Heico.Core`, `Heico.Server`, `Heico.Client`, `Heico.Tests` |
| State at writing | Builds; 158 of 158 tests pass (`dotnet test`, about 15 s) |

This one file brings together the documents that IEEE standards normally keep separate:

| Part | Content | Standard followed |
|---|---|---|
| I | Software Project Management Plan (SPMP) | IEEE 1058 / ISO/IEC/IEEE 16326 |
| II | Software Requirements Specification (SRS) | ISO/IEC/IEEE 29148 (formerly IEEE 830) |
| III | Architecture description | ISO/IEC/IEEE 42010 |
| IV | Software Design Description (SDD) | IEEE 1016 |
| V | Interface (wire protocol) specification | IEEE 1016 interface viewpoint |
| VI | Test and verification and validation plan | IEEE 829 / ISO/IEC/IEEE 29119-3, IEEE 1012 |
| VII | Configuration management plan | IEEE 828 |
| VIII | Coding standard and contributor guide (for humans and AI assistants) | — |
| IX | Known issues, open questions, backlog | — |
| X | Decision log (architecture decision records) | — |
| Appendices | Glossary, file map, settings reference, error-code table, history | — |

---

# Part I — Software Project Management Plan

## 1. Project overview

### 1.1 Purpose
Heico lets one public **server** offer an OpenAI-compatible inference API without running inference itself. The work is done by **agents** (also called *runners* or *clients*): machines with GPUs running `llama.cpp` (`llama-server`). Each agent opens an outbound, persistent TLS connection to the server. The server sends API requests down that connection. The agent forwards them to its local `llama-server` and streams the answer back.

Why the agent connects out: runners may be behind NAT or a firewall, so they need no open inbound port. The server is the only public endpoint.

### 1.2 Scope
In scope:
- A secure server↔agent transport: a framed binary protocol, a pre-TLS filter, TLS with a self-signed certificate, mutual proof of a shared secret that detects man-in-the-middle attacks, heartbeats, reconnection, and resource limits.
- Multiplexing many HTTP-like request/response streams over one agent connection (planned).
- An agent-side proxy to `llama-server` (planned).
- A server-side OpenAI-compatible HTTP API (`/v1/*`) that picks an agent and streams the answer through (planned).
- Hardening (planned): DDoS measures, client identity, monitoring.

Out of scope (for now): running models on the server, model management on the agents, billing, a web UI, scheduling across clusters.

### 1.3 Deliverables
| Deliverable | Form |
|---|---|
| `Heico.Server` | .NET console app (Linux, Windows or macOS), `appsettings.json` |
| `Heico.Client` (the agent) | .NET console app, `appsettings.json`, stores `client.id` and (if needed) `machine.id` next to the binary |
| `Heico.Core` | Shared library: protocol, configuration base, logging, common utilities |
| `Heico.Tests` | xUnit test suite |
| `project.md` | This document |

### 1.4 Current status summary (2026-12-04)
| Area | State |
|---|---|
| Logging (`Heico.Core/Logging`) | Done, tested; the original verified component |
| Configuration (base, server, client) | Done, tested |
| Framing, messages, MessagePack serialization | Done, tested |
| Server: accept loop, slot tables, init check, TLS, mutual proof, heartbeat watchdog, rejection | Done, tested |
| Client: connect loop, progressive reconnect delay, handshake, heartbeat sender | Done, tested |
| Request/response streaming over the connection | **Not present.** It was implemented earlier (old plan, step 6), then removed in commit `cf62b99` ("Remove all not working") during the rework. It has to be redesigned on the new framing. |
| `llama.cpp` proxy on the agent | **Not present.** Implemented earlier (step 7), removed in `cf62b99`. `Llama:BaseUrl` is still read by `ClientConfig` but not used. |
| OpenAI API on the server | Not started |
| DDoS protection beyond limits and timeouts | Deferred |
| Uncommitted work | `SlotTable` moved from `Heico.Core/Struct` to `Heico.Core/Common` (namespace `Heico.Core.Common`); `AgentServer.cs` and `Tests/AgentServerExtensions.cs` were updated to match |

## 2. Organization

| Role | Who | Responsibilities |
|---|---|---|
| Owner, architect, reviewer | The repository owner | Makes every design decision, edits code by hand, reviews all generated code, commits |
| Implementation assistant | AI coding assistant (Claude Code) | Implements requested changes, writes tests, reviews, explains; follows Part VIII strictly |

Way of working: the owner and the assistant discuss a design first, the owner decides, the assistant implements small steps, and the owner reviews and often re-edits by hand. Changes the owner made by hand are final unless the owner reopens them.

## 3. Process model
- Iterative and incremental. Each step ends with `dotnet build` and `dotnet test` both green before the next step starts.
- Talk first, then code: protocol, security and architecture changes are discussed and agreed before anything is implemented.
- Only explicitly agreed scope gets implemented. Objections and suggestions go to the owner as questions, not as unrequested edits.
- Real apps are not run by the assistant. Verification is done by tests; the owner runs the end-to-end checks.

## 4. Roadmap and milestones

Status legend: ✅ done · 🔄 in progress · ⏳ planned · 💤 deferred

| # | Milestone | Content | Status |
|---|---|---|---|
| M0 | Repository and logging | Solution, three projects, `Log`, scratch files moved to `Drafts/` | ✅ |
| M1 | Test project | `Heico.Tests` (xUnit), logger tests, console capture | ✅ |
| M2 | Configuration | `Configuration` base + `ServerConfig` / `ClientConfig`, machine id, client id, derived codes | ✅ |
| M3 | Protocol core | 7-byte frame header, `Message` / `PayloadMessage` / `PackMesssage`, `MessageFactory`, `ErrorCode` + descriptions, `ConnectionBase` | ✅ |
| M4 | Server transport | `AgentServer` (accept loop, pending/active `SlotTable`s), server `Connection` (init check, TLS, proof, heartbeat watchdog, reject) | ✅ |
| M5 | Client transport | `Agent` (connect loop, `ProgressiveDelay`), client `Connection` (`RunAsync`, handshake, heartbeat) | ✅ |
| M5.1 | Review clean-up | Items in §IX.1 the owner chooses to take | ⏳ |
| M6 | Request multiplexing | Stream messages (extension = stream id), server-side request API, agent-side handler interface, cancellation, per-stream errors | ⏳ |
| M7 | Agent → llama.cpp proxy | Forward `/v1/*` to `Llama:BaseUrl`, stream the response, filter headers | ⏳ |
| M8 | Server OpenAI API | Kestrel `/v1/*`, choose an agent, stream the response through, bearer-key placeholder, 502/503 mapping, request size limit | ⏳ |
| M9 | Agent identity and registry | Assigning and persisting `ClientId`, tracking reconnects, capabilities (models) per agent, choosing an agent | ⏳ |
| M10 | Hardening | Per-IP limiter, trusted-IP list, pre-TLS proof-of-work challenge, real API keys, metrics | 💤 |
| M11 | Packaging and deployment | Publish profiles, service units, sample configs, operations guide | 💤 |

Detailed next steps:
1. **Commit** the pending `SlotTable` move once the owner is ready (the assistant doesn't commit unless asked).
2. **M5.1:** go through §IX.1 with the owner; apply only what is approved.
3. **M6 design session:** agree on message numbers and classes (draft in §V.8), flow control and cancellation. Then implement in `ConnectionBase` and both `Connection`s, with tests.
4. **M7:** bring back the agent proxy. The removed `LlamaProxy` (git `cf62b99^:Heico.Client/LlamaProxy.cs`) is a reference only, not to be restored blindly.
5. **M8:** add the server API, an end-to-end test with an `HttpListener` stand-in for llama, then a manual test against a real `llama-server`.

## 5. Risk register

| ID | Risk | Likelihood | Impact | Mitigation |
|---|---|---|---|---|
| R1 | A weak shared secret is brute-forced from a captured pre-TLS `AuthorisationCode` | Medium | High | Warn when the secret is under 16 characters; recommend long random secrets; the code is a filter only (the HMAC key is derived separately) |
| R2 | Connection floods or slow-loris on the handshake | Medium | Medium | `MaxPending` slots, `InitTimeout`, `HandshakeTimeout`, immediate `ServerBusy`; later a per-IP limiter and proof-of-work (M10) |
| R3 | A fake server pushes malicious jobs to agents | Low | High | The agent checks the server's HMAC proof over the certificate hash and its own challenge, and disconnects on a mismatch |
| R4 | Heartbeat settings differ between server and agent, so agents get dropped | Medium | Medium | Document that the agent's interval must be below 2× the server's; consider sending the interval in `AcceptInit`/`AcceptProof` later |
| R5 | The owner's hand edits are lost by assistant rewrites | Was real | High | Rules in Part VIII: re-read before editing, targeted edits, no renames or refactors without asking |
| R6 | The removed streaming/proxy code is lost knowledge | Low | Medium | It is kept in git history (`cf62b99^`); a summary is in §V.8 |
| R7 | `async void` server handshake: an exception from `finally` crashes the process | Low | High | Keep the `finally` callbacks exception-free; possible later change to return a `Task` (owner's decision) |
| R8 | No real `llama-server` on the development machine | High | Medium | Stand-in HTTP server in tests; manual test before release |

---

# Part II — Software Requirements Specification

## 1. Introduction
### 1.1 Product perspective
```
 API caller ──HTTPS /v1/*──▶  Heico.Server  ◀══ TLS (agent-initiated) ══▶  Heico.Client (agent) ──HTTP──▶ llama-server
 (OpenAI SDK, curl…)          public host        persistent, multiplexed       GPU machine, may be NAT'ed      local
```
### 1.2 Stakeholders and user classes
| Class | Needs |
|---|---|
| API caller | A standard OpenAI-compatible endpoint, streaming answers, low overhead |
| Agent operator | A simple config (server IP, port, secret), automatic reconnects, no inbound ports, clear logs |
| Server operator | Bounded resources, clear logs, a shared secret instead of a PKI |
| Owner/developer | Simple, readable code that they understand fully |

### 1.3 Operating environment
- .NET 10 (`net10.0`), C# 14 (extension members are used in tests), `ImplicitUsings` and `Nullable` enabled.
- Windows, Linux and macOS for both apps (machine-id lookup supports all three).
- NuGet packages: `MessagePack` 3.1.12; `Microsoft.Extensions.Configuration.Json` / `.Binder` 10.0.0; tests: xUnit 2.9.3, `xunit.runner.visualstudio` 3.1.4, `Microsoft.NET.Test.Sdk` 17.14.1.

### 1.4 Constraints
- Neither side has a CA-issued certificate. The server uses a self-signed certificate. Trust comes only from the shared secret.
- The shared secret is never sent in any form that can be used to compute the in-TLS proofs.
- One frame payload is at most 65 535 bytes (u16 size), so large bodies are chunked.
- Settings come from `appsettings.json` only; config objects hold only settings (§VIII.3).

### 1.5 Assumptions
- One shared secret for the whole deployment (all agents and the server).
- Agents trust whatever certificate the server shows; man-in-the-middle detection is done by the proof.
- Server and agents roughly agree on heartbeat settings.

## 2. Functional requirements

IDs are stable; status is ✅ implemented and tested, ⏳ planned, 💤 deferred.

### 2.1 Connection setup (server)
| ID | Requirement | Status |
|---|---|---|
| FR-S-01 | The server listens on `Server:Address` (any address when the setting is empty, invalid or `0.0.0.0`) and `Server:Port` (default 9093). | ✅ |
| FR-S-02 | Every accepted socket takes a slot in the *pending* table (size `Server:MaxPending`). With no free slot, the server sends `Error(ServerBusy)` right away and closes. | ✅ |
| FR-S-03 | The first frame header must arrive within `Server:InitTimeout`, or the server sends `Error(InitTimeout)`. | ✅ |
| FR-S-04 | The server checks the header **before reading the payload**: the type must be `ClientInit` (else `InvalidInitCode`); the magic must be `0x4845` (else `InvalidInitMagic`); the size must be > 0 (else `InvalidInitSize`); the protocol must equal the server's (else `ProtocolMissmatch`). | ✅ |
| FR-S-05 | The server reads and deserializes the `ClientInit` payload (failure → `DeserialisationError`) and compares `Code` with `AuthorisationCode` in constant time (else `InvalidAuthorisationCode`). | ✅ |
| FR-S-06 | The server sends `AcceptInit` with a fresh 32-byte random challenge, then performs TLS as the TLS server with its certificate. | ✅ |
| FR-S-07 | The server expects `ClientProof` (else `ProofNotReceived`; on wrong shape `DeserialisationError`). The client challenge must be 32 bytes (else `WrongChallengeSize`). The proof must equal `HMAC(TlsCode, certHash ‖ serverChallenge)` (else `AuthenticationFailed`). | ✅ |
| FR-S-08 | The server answers `AcceptProof = HMAC(TlsCode, certHash ‖ clientChallenge)`. | ✅ |
| FR-S-09 | The whole handshake (from accept to proof) is limited by `Server:HandshakeTimeout`, else `Error(HandshakeTimeout)`. | ✅ |
| FR-S-10 | After the handshake the connection moves to the *active* table (size `Server:MaxAgents`). When the table is full: `Error(AgentLimitReached)` (sent inside TLS). | ✅ |
| FR-S-11 | Every rejection: log a Warning, send `Error(code)`, `Shutdown(Send)`, read at most 1 KB of what is already available (never wait), close. This avoids a TCP reset, so the peer can read the code. | ✅ |
| FR-S-12 | On shutdown the server stops accepting, sends `Error(ServerStopping)` to all pending and active connections, and waits until both tables are empty. | ✅ |

### 2.2 Session (server)
| ID | Requirement | Status |
|---|---|---|
| FR-S-20 | Any message received resets a silence timer of 2 × `Server:HeartbeatInterval`. When it expires: `Error(HeartbeatTimeout)` and close. | ✅ |
| FR-S-21 | `Heartbeat` is logged at Verbose. Unknown or unexpected message types are logged at Warning and **do not** close the connection. | ✅ |
| FR-S-22 | A graceful close by the agent (end of stream) is logged at Info; the slot is freed. | ✅ |

### 2.3 Agent (client)
| ID | Requirement | Status |
|---|---|---|
| FR-C-01 | The agent connects to `Server:Address`:`Server:Port` (an IP address) with a connect timeout of `Server:HandshakeTimeout`. | ✅ |
| FR-C-02 | It sends `ClientInit` with the protocol version, client info (name, type, version, machine id, client id) and `AuthorisationCode`. | ✅ |
| FR-C-03 | It expects `AcceptInit` with a 32-byte challenge. An `Error` frame becomes a `ProtocolException` (the server's code, logged). Any other type or size is a local protocol violation (`InvalidDataException`). | ✅ |
| FR-C-04 | It performs TLS as the TLS client and accepts any server certificate. It hashes the received certificate (`SHA256(raw cert data)`). | ✅ |
| FR-C-05 | It sends `ClientProof { Proof = HMAC(TlsCode, certHash ‖ serverChallenge), Challenge = 32 random bytes }`. | ✅ |
| FR-C-06 | It checks `AcceptProof` against `HMAC(TlsCode, certHash ‖ clientChallenge)` in constant time. On a mismatch it sends `Error(AuthenticationFailed)` (the **only** error the client ever sends) and fails with `SecurityException`. | ✅ |
| FR-C-07 | The whole client handshake is bounded by `Server:HandshakeTimeout`; on expiry it fails with `OperationCanceledException`, logged as "Connection time out". | ✅ |
| FR-C-08 | After the handshake it resets the reconnect delay, logs Info "Connected to server", sends `Heartbeat` every `Server:HeartbeatInterval`, and receives messages. A server `Error` ends the session. | ✅ |
| FR-C-09 | It always reconnects after any failure, including server errors. The delay starts at `ReconnectMinDelay`, doubles after each failed attempt, is capped at `ReconnectMaxDelay`, and resets on a successful handshake. | ✅ |
| FR-C-10 | It stops cleanly on Ctrl+C (`Agent.Dispose` cancels and waits for the loop). | ✅ |
| FR-C-11 | Client id: read from `client.id` next to the binary (`Guid.Empty` if missing); a setter persists it. Who assigns it is still to be designed (M9). | 🔄 |

### 2.4 Request routing (planned)
| ID | Requirement | Status |
|---|---|---|
| FR-R-01 | Many concurrent requests share one agent connection, each on its own stream id. | ⏳ M6 |
| FR-R-02 | Bodies travel in chunks of at most 65 535 bytes (the frame limit); responses stream with low latency (flush per chunk). | ⏳ M6 |
| FR-R-03 | The server can cancel a stream (the caller went away); the agent aborts the llama request. | ⏳ M6/M7 |
| FR-R-04 | The agent can fail a single stream without dropping the connection. | ⏳ M6 |
| FR-R-05 | The agent forwards only `/v1/*` paths to `Llama:BaseUrl`; other paths get 404 without reaching llama. | ⏳ M7 |
| FR-R-06 | The agent drops `Authorization`, `Host`, `Content-Length` and hop-by-hop headers when forwarding. | ⏳ M7 |
| FR-R-07 | The server exposes `/v1/*` (Kestrel), checks a bearer key (placeholder that accepts everything at first), picks an agent, and streams the answer through. | ⏳ M8 |
| FR-R-08 | No agent available → 503; an agent fails before headers → 502; after headers → the stream is cut. | ⏳ M8 |
| FR-R-09 | A request size limit on the API. | ⏳ M8 |

### 2.5 Hardening (deferred)
| ID | Requirement | Status |
|---|---|---|
| FR-H-01 | Per-IP limit on failed or unfinished handshakes (draft: 3 per 30 s, reset on success; IPv6 keyed by /64). | 💤 |
| FR-H-02 | Recently authenticated IPs bypass the pending cap or have a reserved pool. | 💤 |
| FR-H-03 | A pre-TLS proof-of-work challenge: a random per-connection challenge with adjustable difficulty, checked with one hash; no challenge pools (pools can be solved offline). | 💤 |
| FR-H-04 | Real API keys for callers. | 💤 |

## 3. Non-functional requirements
| ID | Category | Requirement |
|---|---|---|
| NFR-SEC-01 | Security | The secret is never sent. Pre-TLS only `SHA256("HeicoClientAuthCode" + secret)` is sent, which reveals nothing about the HMAC key `SHA256("HeicoTlsCode" + secret)`. |
| NFR-SEC-02 | Security | A man in the middle is detected by both sides: each proof binds the TLS certificate hash, and a relay with its own certificate yields a different hash. |
| NFR-SEC-03 | Security | All secret comparisons use `CryptographicOperations.FixedTimeEquals`. |
| NFR-SEC-04 | Security | MessagePack deserialization uses `MessagePackSecurity.UntrustedData`. |
| NFR-SEC-05 | Security | The server validates the init header before allocating or parsing the payload. |
| NFR-SEC-06 | Security | A secret under 16 characters logs a warning at startup (no hard limit). |
| NFR-RES-01 | Resources | Fixed-size connection tables; no unbounded growth from unauthenticated peers. |
| NFR-PERF-01 | Performance | One write and one flush per frame; each frame is built before taking the send lock; a frame write is never cancelled midway, so a cancelled write can't leave a half-written frame. |
| NFR-PERF-02 | Performance | Slot search is O(n) on a fixed array; this is acceptable because connecting is rare. |
| NFR-REL-01 | Reliability | The agent never gives up reconnecting; backoff with a cap. |
| NFR-REL-02 | Reliability | No dangling tasks on shutdown: the server waits for its tables to empty; the agent waits for its loop. |
| NFR-OBS-01 | Observability | Every handshake step is visible at Debug; lifecycle at Info; refusals and losses at Warning; client-side failures at Error; heartbeats at Verbose. |
| NFR-MNT-01 | Maintainability | One class per file, short classes, minimal abstractions (Part VIII). |
| NFR-PORT-01 | Portability | Windows, Linux, macOS. |

## 4. External interfaces
- **Network (server↔agent):** binary protocol, Part V.
- **Network (API caller↔server):** OpenAI-compatible HTTP (M8).
- **Network (agent↔llama):** HTTP to `Llama:BaseUrl` (M7).
- **Files:** `appsettings.json` (Appendix C); `client.id` and `machine.id` (agent and server, next to the binary).
- **Console:** log output (Part IV §6); Ctrl+C for a graceful shutdown.

---

# Part III — Architecture Description

## 1. Stakeholder concerns → views
| Concern | View |
|---|---|
| What runs where, who connects to whom | Context view (§2) |
| Code organization and dependencies | Module view (§3) |
| Threads, tasks, cancellation, shutdown | Concurrency view (§4) |
| Trust and threats | Security view (§5) |

## 2. Context view
- **Server**: one process, public. Listens for agents on TCP `Server:Port` (default 9093). Later also serves HTTP `/v1/*`.
- **Agent**: one process per GPU machine. Opens an outbound connection to the server, reconnects forever, and later talks to a local `llama-server`.
- The connection is always **started by the agent**; TLS roles are agent = TLS client, server = TLS server with the certificate.

## 3. Module view

```
Heico.Core            (no dependency on Server/Client)
├── Configuration.cs          abstract base for settings
├── Common/                   ProgressiveDelay, Proof (in Security.cs), SlotTable<T>
├── Logging/                  Log, LogEntry, LogLevel
└── Protocol/                 ConnectionBase, Message, PayloadMessage, PackMesssage,
    │                         MessageFactory, MessageType, PayloadAttribute,
    │                         ErrorCode, ErrorCodeExtensions, ProtocolException
    └── Messages/             ClientInit, ClientInfo, ProofChallange
Heico.Server  → Core
├── Program.cs                creates self-signed cert, ServerConfig, AgentServer; waits for Ctrl+C
├── ServerConfig.cs
└── Router/                   AgentServer, Connection (server side)
Heico.Client  → Core
├── Program.cs                ClientConfig, Agent; waits for Ctrl+C
├── ClientConfig.cs
└── Router/                   Agent, Connection (client side)
Heico.Tests   → Core, Server, Client
Drafts/                       old scratch files, NOT in any project; never delete, fix or reuse
```

Namespaces follow folders: `Heico.Core`, `Heico.Core.Common`, `Heico.Core.Logging`, `Heico.Core.Protocol`, `Heico.Core.Protocol.Messages`, `Heico.Server`, `Heico.Server.Router`, `Heico.Client`, `Heico.Client.Router`.

Both apps have a class called `Connection` (in different namespaces): they are different apps, and the names are deliberately symmetrical. The shared code lives in `ConnectionBase`.

## 4. Concurrency view

### Server
- `AgentServer` constructor: create tables, start `TcpListener`, `Task.Run(AcceptLoopAsync)`.
- **Accept loop:** accept → `new Connection(...)` → `_pending.TryAdd` → either `await RejectAsync(ServerBusy)` or `connection.HandshakeAsync(slot, token)`.
  - `HandshakeAsync` is `async void`: it runs synchronously only up to its first real `await` (the header read), then returns to the accept loop. A slow client therefore doesn't block accepting.
- Each connection runs its own handshake and then its read loop on the thread pool.
- **Callbacks:**
  - `onEstablished(connection) → bool`: moves the connection pending → active and calls `connection.Accept(newSlot)`.
  - `onDisconnected(connection)`: frees the slot in the right table; on shutdown, when both tables are empty, it sets `_disposed`.
- **`Dispose`:** cancel the token → `_listener.Stop()` → wait for the accept loop → wait on `_disposed` while any table is non-empty. Each connection reacts to cancellation by rejecting with `ServerStopping`.

### Agent
- `Agent` constructor: `Task.Run(ConnectLoopAsync)`.
- **Loop:** `ConnectAsync()` (TCP connect with timeout, then `await new Connection(...).RunAsync(token)`) → if not cancelled, wait `ProgressiveDelay.Next()` and repeat.
- **`Connection.RunAsync`:** `HandshakeAsync` (linked deadline CTS of `HandshakeTimeout`) → `onEstablished` (= `ProgressiveDelay.Reset`) → `ListenAsync`. `ListenAsync` runs `ReceiveAsync` and `HeartbeatAsync` on one linked CTS; when either ends, the other is cancelled and the first result is awaited (so its exception surfaces). `RunAsync` catches and logs everything and always `Dispose`s.
- **`Agent.Dispose`:** cancel → wait for the loop → dispose the CTS.

### Shared sending rule
`ConnectionBase.SendAsync` builds the full frame (`message.Frame()`) **before** taking the `SemaphoreSlim(1,1)`. It then writes and flushes with `CancellationToken.None`. Only waiting for the lock can be cancelled. Two tasks (heartbeat and replies, later streams) can therefore send safely.

## 5. Security view

### 5.1 Secrets and derived keys
| Name | Derivation | Where used | Exposure |
|---|---|---|---|
| Secret | `Server:Secret` in settings, any string | Never used directly | Never sent |
| `AuthorisationCode` | `SHA256(UTF8("HeicoClientAuthCode" + secret))` | In `ClientInit.Code`, compared by the server pre-TLS | Sent in **plaintext**: a replayable early filter only; it does not authenticate anything |
| `TlsCode` | `SHA256(UTF8("HeicoTlsCode" + secret))` | HMAC-SHA256 key for both proofs | Never sent |
| Certificate hash | `SHA256(cert.GetRawCertData())` | Binds the proofs to the TLS session's certificate | Public |

### 5.2 Why the protocol resists a man in the middle
A relay that terminates TLS must show its own certificate to the agent. The agent then computes its proof over **H′** (the relay's certificate hash), while the server checks against **H** (its own). The proofs don't match, so the server rejects. In the other direction, the relay can't produce `HMAC(TlsCode, H′ ‖ clientChallenge)` without the key, so the agent rejects. The agent checks the server because a fake server could otherwise push malicious jobs to it.

Ordering: the **agent proves first**, then the server. The server therefore never acts as a signing oracle for an unauthenticated peer. Challenges are fresh 32-byte random values from both sides, so replay doesn't work.

### 5.3 Threats and mitigations
| Threat | Mitigation | Status |
|---|---|---|
| Passive eavesdropping | TLS (the system's default protocol; logs show `Tls12`/`Tls13`) | ✅ |
| Active man in the middle | Certificate-bound HMAC proofs both ways | ✅ |
| Rogue agent without the secret | `AuthorisationCode` filter, then the HMAC proof | ✅ |
| Replay of a captured `AuthorisationCode` | Gets past the filter only; still fails the in-TLS proof | ✅ |
| Fake server | The agent checks the server proof; on failure it sends `AuthenticationFailed` and drops | ✅ |
| Handshake flood / slow-loris | `MaxPending`, `InitTimeout`, `HandshakeTimeout`, immediate `ServerBusy` | ✅ |
| Oversized or malformed payloads | u16 size cap, header checks before the payload, `UntrustedData` MessagePack, `DeserialisationError` | ✅ |
| Connection-count DDoS from many IPs | Per-IP limiter, trusted IPs, proof-of-work | 💤 |
| Network-level floods (SYN etc.) | Out of scope (infrastructure) | — |
| Offline brute force of a weak secret from `AuthorisationCode` | Short-secret warning; operator guidance | ⚠️ |

---

# Part IV — Software Design Description

## 1. Messages

| Class | Role |
|---|---|
| `Message` | Header-only message: `Type`, `Extension` (u32), `Size` (u16). `Frame()` returns the 7-byte header. Constructors: public `(type, extension = 0)`, protected `(type, size, extension)`, protected `(ReadOnlySpan<byte> header)`. `WriteHeader`, `ReadExtension` and `ReadSize` are protected helpers. Properties are `[IgnoreMember]` for MessagePack. |
| `PayloadMessage` (sealed) | Raw-bytes message. A single buffer `_payload = header + payload`. `Payload` is `Memory<byte>` over the bytes after the header. Created either for sending (`(type, size, extension)`, writes the header) or from a received header (`(header)`, allocates `Size` bytes for `ReadPayloadAsync` to fill). `Frame()` returns `_payload` with no copy. `Unpack<T>(type, code = InvalidType)` checks the type (else `ProtocolException(code)`) and deserializes (else `ProtocolException(DeserialisationError)`); it copies `Extension` into the result. |
| `PackMesssage` (abstract) | Base for MessagePack messages. `Frame()` serializes `GetType()` into an `ArrayBufferWriter` after a reserved 7-byte header, enforces the 65 535-byte limit (`InvalidOperationException`), sets `Size`, writes the header, and returns the buffer with no extra copy. `PackOptions = Standard.WithSecurity(UntrustedData)`. |
| `ClientInit` | `[Key(1)] ClientInfo Client`, `[Key(2)] byte[] Code`. Extension = `Magic (0x4845) << 16 | protocol`; `Protocol` is read from the extension (`[IgnoreMember]`). `ToString()` is compact (the code shows its first and last 4 bytes in hex). |
| `ClientInfo` | `[Key 1..6] VersionMajor, VersionMinor, Name, Type, Machine, Id (Guid)`. Built from `Configuration` + name/type/id. `ToString` shortens Machine and Id to 8 characters. Kept separate so the server can store it as `Connection.Client` without the code. |
| `ProofChallange` | `[Key(1)] byte[] Proof`, `[Key(2)] byte[] Challenge`. Constructors: `()`, `(int proofSize, int challengeSize)`, `(byte[] proof, byte[] challenge)`. |
| `MessageFactory` | `Error(code)`, `AcceptInit(size)` (random), `AcceptProof(size, secret, cert, challenge)`, `ProofChallange(challengeSize, proofSize, secret, cert, challenge)` (random challenge plus proof). |
| `MessageType` (enum : byte) | Each member has a `[Payload(typeof(...))]` naming the class that carries it (a test checks this). |
| `Proof` (in `Common/Security.cs`) | `Compute(dest, secret, cert, challenge) = HMACSHA256(secret, cert ‖ challenge)`; `Check(...)` uses `FixedTimeEquals`. |

Design rule (owner's): don't create a class per message variant. Empty messages are `Message(type, extension)`, raw-byte messages are `PayloadMessage`, and only MessagePack messages get their own class.

## 2. `ConnectionBase` (shared)
- Constructor: takes a connected `Socket`, sets `NoDelay`, wraps it in a `NetworkStream`, and computes `Endpoint` (IPv4-mapped addresses are shown as IPv4).
- Reading: `ReadHeaderAsync` (7 bytes → `PayloadMessage`), `ReadPayloadAsync(message)` (fills `message.Payload`), `ReadMessageAsync` (both). These are the only read methods.
- Sending: `SendAsync(Message, token)`, a single method for all message kinds (§III.4).
- TLS: `StartTls()` swaps the active stream to a new `SslStream` over the network stream and returns it. The caller authenticates it.
- `ReceiveAsync(token)`: a loop of `ReadMessageAsync` → `HandleAsync` (abstract).
- `ToErrorCode(uint)`: a defined `ErrorCode` within `short` range, else `Unknown`.
- `ChallengeSize = HMACSHA256.HashSizeInBytes` (32).
- `Dispose`: TLS stream, network stream, socket.

## 3. Server side

### `AgentServer`
Owns `_pending` and `_active` (`SlotTable<Connection>`), the listener and the accept loop (§III.4). It logs:
- Info "Listening for agents on port N" and "Stopped listening for agents";
- Error when an accept fails (with a 100 ms back-off);
- Verbose for each incoming connection;
- Debug when a slot is removed.

### `SlotTable<T>`
A fixed array.
- `TryAdd`: `Interlocked.Increment` of the count, refused at once when over capacity. Then a circular search from the last used index, claiming a slot with `Interlocked.CompareExchange`. Returns the index, or −1.
- `Remove(index, item)`: compare-exchange back to null, then decrement.
- The slot index is the connection's id **within that table**. It changes on the move from pending to active, and the move is logged.

### Server `Connection`
- State:
  - `Slot` (−1 before a slot is assigned), `Accepted`, `Client` (`ClientInfo`);
  - `Marker`, the log prefix: `[ip]` before a slot, `{slot}* [ip]` while pending, `{slot} [ip]` once active.
- `HandshakeAsync(slot, token)` (`async void`):
  1. Set the slot and log Debug "accepted".
  2. With a deadline of `HandshakeTimeout`, run `InitAsync` and then `AuthenticateAsync`.
  3. Call `_onEstablished(this)`, or throw `ProtocolException(AgentLimitReached)`.
  4. Log Info "connected", then `ListenAsync`.
  5. Exception mapping:
     - `ProtocolException` → `RejectAsync(code)`;
     - cancellation from the server token → `RejectAsync(ServerStopping, CancellationToken.None)`;
     - any other cancellation → `RejectAsync(HandshakeTimeout)`;
     - `EndOfStreamException` while accepted → Info "connection closed gracefully";
     - any other exception → Info "connection closed" / "handshake failed", then `RejectAsync(UnexpectedError)`.
  6. `finally`: `Dispose()` and `_onDisconnected(this)`.
- `InitAsync`: header read with a nested `InitTimeout` → header checks (FR-S-04) → payload read → `Unpack<ClientInit>` → Debug log of the init → code check → `Client = init.Client`.
- `AuthenticateAsync`: FR-S-06…08; logs Debug "TLS established > {protocol}".
- `ListenAsync`: a linked `_silence` CTS with `CancelAfter(2 × HeartbeatInterval)`, re-armed in `HandleAsync` on every message; expiry → `ProtocolException(HeartbeatTimeout)`.
- `RejectAsync(code, token)`: FR-S-11; it swallows all exceptions (the socket is closing anyway).
- `Accept(slot)`: called by `AgentServer.OnEstablished`; updates `Marker`, `Slot` and `Accepted`.

## 4. Client side

### `Agent`
Connect loop with `ProgressiveDelay` (§III.4). It logs:
- Debug "Connecting to ip:port";
- Error "Can't connect > time out | message";
- Info "Reconnecting in N s".

### Client `Connection`
- `RunAsync(token)` maps exceptions to log lines:
  - cancellation by the agent token → silent;
  - `ProtocolException` → Error "Rejected > {description}";
  - `OperationCanceledException` → Warning "Connection time out";
  - `EndOfStreamException` → Info "Connection closed by server";
  - any other exception → Error "Connection error > {message}".
- `HandshakeAsync(token)` is public so tests can drive it. Every step uses the linked `deadline.Token`.
- `ListenAsync(token)` is public for tests.
- `ExpectAsync(type)`: an `Error` frame → `ProtocolException(code)`; another type → `InvalidDataException`.
- `HandleAsync`: `Error` → `ProtocolException`; anything else → Warning "Unexpected message type".
- **Client error convention (owner's rule):**
  - `ProtocolException` is created only from a code the server sent;
  - local protocol violations throw `InvalidDataException`;
  - security failures throw `SecurityException`;
  - the client sends an `Error` only for `AuthenticationFailed`.
- The TLS client options (accept any certificate, `TargetHost` = server address) are built inside `HandshakeAsync`, **not** in `ClientConfig`.

## 5. Configuration design
- `Configuration` (abstract, Core) reads `appsettings.json` from `AppContext.BaseDirectory`; a full path also works. It is optional: missing keys mean defaults.
- Values are read **once in the constructor**, one line each: key plus default. Typed `Get(key, default)` overloads exist for `string`, `int`, `TimeSpan`, `LogLevel`.
- **Base** (shared): `Version` (entry assembly), `LogLevel`, `Protocol` (const 1), `MachineId`, `ServerAddress`, `ServerPort`, `AuthorisationCode`, `TlsCode`, plus the short-secret warning.
- **`ServerConfig(file, cert)`**: `MaxAgents`, `MaxPending`, `InitTimeout`, `HandshakeTimeout`, `HeartbeatInterval`; `TlsOptions` and `CertHash` come from the certificate passed in. Putting them here was the owner's choice.
- **`ClientConfig(file)`**: `ClientName`, `ClientType`, `ClientId` (get/set, persisted in `client.id`), `HandshakeTimeout`, `HeartbeatInterval`, `ReconnectMinDelay`, `ReconnectMaxDelay`, `LlamaUrl`.
- **Rule:** config classes hold settings only. Derived runtime objects (e.g. client TLS options) are built where they are used.
- **Machine id:**
  - Windows: `HKLM\SOFTWARE\Microsoft\Cryptography\MachineGuid`.
  - macOS: `IOPlatformUUID` from `ioreg`.
  - Linux: `/etc/machine-id` or `/var/lib/dbus/machine-id`.
  - Fallback: a GUID stored in `machine.id` next to the binary, with a warning.
  - No network data is used, so cloned VMs differ wherever the OS id differs.
- **Server certificate:** created at every start in `Program.CreateSelfSigned()`: ECDSA P-256, `CN=Heico`, valid from 1 day ago for 10 years, loaded through a PKCS#12 export so the private key is usable by `SslStream`.

## 6. Logging design
- `Log` is static on the outside, with a singleton inside. Entries go to a `BlockingCollection`, drained by a background thread named "Log" that writes coloured console output.
- Output format: `HH:mm:ss L [Caller] message`. `L` is the first letter of the level. `Caller` is the declaring class, with async/lambda wrapper classes skipped.
- `SetLevel(None)` flushes and stops; any other level starts the logger. It also flushes on process exit.
- Levels: `None 0, Error 1, Warning 2, Info 3, Debug 4, Verbose 5`. A message is logged when `level ≤ configured`.
- Format strings use `string.Format`. **A placeholder count that doesn't match the arguments throws `FormatException`** at the call site, as happened once in the handshake.
- Conventions:
  - Info: lifecycle (listening, connected, closed, shutdown).
  - Warning: rejections, timeouts, unexpected messages, config problems.
  - Error: failures on the client, failed accepts.
  - Debug: every handshake step and slot move.
  - Verbose: heartbeats, raw connections.
- Message style: `"{Marker}: what happened > detail"`, short and professional. The separator is ` > `.

## 7. Error handling design
- Errors travel as `Error` frames whose **extension** holds the code (`(ushort)code`). There is no payload. The sender closes right after.
- `ErrorCode : short` is grouped like HTTP: 4xx = the peer's fault, 5xx = the server can't serve now. `Unknown = -1` is local only, used for codes the receiver doesn't know.
- Each code has a `[Description]`; `code.GetDescription()` reads them once into a dictionary, and falls back to the member name.
- `ProtocolException(code)`: `Message` = description, `Code` = code.

---

# Part V — Wire Protocol Specification (protocol version 1)

## 1. Frame
```
offset  size  field       encoding
0       1     type        u8 (MessageType)
1       4     extension   u32 big-endian, meaning depends on type
5       2     size        u16 big-endian, payload length 0..65535
7       size  payload     raw bytes or MessagePack, depending on type
```
`Message.HeaderSize = 7`.

## 2. Message types
| Value | Name | Direction | Class | Extension | Payload |
|---|---|---|---|---|---|
| 1 | `Heartbeat` | A→S | `Message` | 0 | none |
| 2 | `Error` | both (the agent only sends `AuthenticationFailed`) | `Message` | error code | none |
| 11 | `AcceptInit` | S→A | `PayloadMessage` | 0 | 32-byte random server challenge |
| 12 | `AcceptProof` | S→A | `PayloadMessage` | 0 | 32-byte HMAC over the client challenge |
| 129 | `ClientInit` | A→S | `ClientInit` (MessagePack) | `0x4845 << 16 \| protocol` | `{1: ClientInfo, 2: Code}` |
| 130 | `ClientProof` | A→S | `ProofChallange` (MessagePack) | 0 | `{1: Proof, 2: Challenge}` |

Numbering convention: simple or raw messages use low numbers; MessagePack messages use 129 and up. **Values are part of the wire format: never renumber, only add.**

## 3. Handshake sequence
```mermaid
sequenceDiagram
    participant A as Agent (TLS client)
    participant S as Server (TLS server)
    A->>S: TCP connect
    Note over S: pending slot or Error(ServerBusy)
    A->>S: ClientInit [ext = magic|proto] {ClientInfo, Code}
    Note over S: header checks before payload (InitTimeout)<br/>Code == AuthorisationCode?
    S->>A: AcceptInit (Ns, 32 bytes)
    A-->>S: TLS handshake (any server cert accepted)
    Note over A,S: H = SHA256(server cert)
    A->>S: ClientProof {HMAC(TlsCode, H‖Ns), Nc}
    Note over S: check proof, |Nc| = 32
    S->>A: AcceptProof HMAC(TlsCode, H‖Nc)
    Note over A: check proof, else send Error(AuthenticationFailed) and close
    Note over S: move to active slot or Error(AgentLimitReached)
    loop every HeartbeatInterval
        A->>S: Heartbeat
    end
    Note over S: silence > 2×HeartbeatInterval → Error(HeartbeatTimeout)
```
`ClientInit` and `AcceptInit` (and any `Error` before TLS) travel in **plaintext**. Everything after the TLS handshake is inside TLS.

## 4. Timing
| Timer | Side | Setting | Default | Effect |
|---|---|---|---|---|
| Init | server | `Server:InitTimeout` | 2 s | No init header in time → `InitTimeout` |
| Handshake | server | `Server:HandshakeTimeout` | 10 s | Not authenticated in time → `HandshakeTimeout` |
| Handshake | agent | `Server:HandshakeTimeout` | 10 s | TCP connect and the whole handshake (each separately bounded) |
| Heartbeat send | agent | `Server:HeartbeatInterval` | 5 s | Sends `Heartbeat` |
| Silence | server | 2 × `Server:HeartbeatInterval` | 10 s | → `HeartbeatTimeout` |
| Reconnect | agent | `ReconnectMinDelay`…`ReconnectMaxDelay` | 1 s … 60 s | Doubles; resets after a successful handshake |

## 5. Error codes
See Appendix D.

## 6. Versioning
- `Configuration.Protocol` = 1. It must match **exactly**, else `ProtocolMissmatch`. Bump it on any incompatible wire change.
- The app version (`Version` from the assembly; `0.1.0` in the csproj) is reported in `ClientInfo` as major and minor only.

## 7. Rejection behaviour
The server sends `Error`, half-closes, drains at most 1 KB that is already buffered, and closes. A peer must be ready to read an `Error` instead of any expected message, at any phase.

## 8. Planned: request streams (M6 — draft, not decided)
Earlier implementation (removed in `cf62b99`):
- Types `RequestHead/Body/End`, `ResponseHead/Body/End`, `StreamError`, `Cancel`.
- The stream id is carried in the frame.
- `RequestHead {Method, Path, Headers: Dictionary<string,string[]>}`, `ResponseHead {Status, Headers}`.
- The body is buffered on the agent; the response is streamed.
- Per-request queues are unbounded.
- There is no heartbeat echo.

Proposal for the new framing (needs the owner's approval):
| Name | Dir | Class | Extension | Payload |
|---|---|---|---|---|
| `RequestBody` | S→A | `PayloadMessage` | stream id | body chunk |
| `RequestEnd` | S→A | `Message` | stream id | — |
| `ResponseBody` | A→S | `PayloadMessage` | stream id | body chunk |
| `ResponseEnd` | A→S | `Message` | stream id | — |
| `Cancel` | S→A | `Message` | stream id | — |
| `StreamError` | A→S | `PayloadMessage` | stream id | UTF-8 reason (or an `ErrorCode` in a second field) |
| `RequestHead` (≥129) | S→A | MessagePack | stream id | method, path, headers |
| `ResponseHead` (≥129) | A→S | MessagePack | stream id | status, headers |

Open design points:
- the stream id allocator on the server (u32, wrap-around);
- back-pressure (bounded per-stream channels?);
- chunk size (16–32 KB keeps streams fair);
- what happens to open streams when an agent disconnects (fail with 502 if headers weren't sent yet, else cut the stream);
- choosing an agent (later: load and models).

---

# Part VI — Test and Verification Plan

## 1. Approach
- Unit and integration tests in `Heico.Tests` (xUnit). Networking tests use real loopback sockets, free ports (`TestConfig.FreePort`), and real TLS with a fixed test certificate (`TestCertificates.Server`).
- No mocks of the code under test. Fake peers are built from `TestConnection` / `SocketPair` / `Interceptor` (a man-in-the-middle relay).
- Tests that share the console or the static `Log` are in the `ConsoleCollection`, which runs them one at a time.
- Each step must end with a green `dotnet build` and `dotnet test`. Run tests with a time limit, because a hang won't end on its own.
- A bug fix comes with a test that **fails without the fix**. Checking this is preferred: revert the fix temporarily, watch the test fail, restore.

## 2. Test inventory (158 test cases, 153 `[Fact]`/`[Theory]` methods)
| File | Methods | Covers |
|---|---|---|
| `Logging/LogTests.cs` | 9 | Format, level filtering, overloads, flushing on `None` |
| `ConfigurationTests.cs` | 11 | Defaults, parsing, address and port validation, derived codes |
| `Identity/ClientIdTests.cs` | 7 | `client.id` read and write |
| `Protocol/MessageTests.cs` | 19 | Round-trips of every message kind, every `MessageType` names a class (`[Payload]`), `ClientInit` extension (magic and protocol), `PayloadMessage` from a header, `AcceptInit`/`AcceptProof`, `Error` code in the extension, `Unpack` (malformed payload, extension copied) |
| `Protocol/ClientInitTests.cs` | 9 | Construction, magic and protocol in the extension, `ToString` |
| `Protocol/ErrorCodeTests.cs` | 4 | Descriptions, `Unknown` |
| `Protocol/ConnectionTests.cs` | 18 | `ConnectionBase` on the wire: byte layout, largest payload, ordering, byte-by-byte reassembly, closed connection, cancelled read, unknown types, error codes, many concurrent senders never interleave |
| `Connection/AgentServerTests.cs` | 33 | Every server rejection path, limits, slot reuse, timeouts, heartbeat drop, unknown messages, shutdown |
| `Connection/ClientConnectionTests.cs` | 9 | Client against the real server (counted, wrong secret, heartbeats, server stop, refusal codes including unknown) and against fake servers (wrong reply or wrong challenge size → `InvalidDataException`, silent server → times out by the deadline) |
| `Connection/ConnectionLogTests.cs` | 5 | Log lines and markers at Debug/Verbose (`0* [127.0.0.1]:`, `0 [127.0.0.1]:`, TLS established, heartbeat) |
| `Connection/ProgressiveDelayTests.cs` | 6 | Doubling, cap, reset, argument checks |
| `Security/AuthenticationTests.cs` | 8 | `Proof` properties; a fake server without the secret or with a proof for another certificate is rejected by the client (`SecurityException`, `AuthenticationFailed` sent); a man-in-the-middle relay is detected even when both ends know the secret |

Helpers:
- `TestConfig`: writes a settings file per test; `Server(...)` and `Client(..., handshakeTimeout)`.
- `TestRunner`: a client `Connection` that runs the handshake, then listens.
- `AgentServerExtensions`: reads the private `_pending`, `_active` and `_slots` by reflection, using a C# 14 `extension` block. **Renaming those fields breaks it**, and its error message says so.
- `Wait`: polling helper.
- `ConsoleCapture`.

## 3. Manual end-to-end check (done by the owner)
1. Start the server, then the agent. The agent logs "Connected"; the server logs "connected" with a slot.
2. Wrong secret → the server logs a rejection; the agent logs Error "Rejected > …" and retries after 1, 2, 4 … s.
3. Kill the agent → the server drops it after about 2× the heartbeat interval (or at once on TCP close).
4. Ctrl+C on the server → the agent logs "Rejected > Server is stopping" and keeps retrying.

## 4. Acceptance criteria per milestone
- M6: concurrent streams don't interleave; cancellation stops the agent's work; a failing stream doesn't drop the connection.
- M7: works against a real `llama-server`, both streaming and non-streaming.
- M8: the OpenAI Python SDK works unchanged against the server URL.

---

# Part VII — Configuration Management Plan

- **VCS:** git. Branches: `main` (main/PR target), `dev` (work). The assistant commits **only when asked**. Commit messages are short and imperative.
- **Build:** `dotnet build Heico.sln`; tests: `dotnet test`. No CI yet (backlog).
- **Ignored files:** `bin/`, `obj/`, IDE folders, `*.user`, secrets files, `appsettings.Development.json`, logs.
- **Versions:** the app version is in each app's csproj (`<Version>0.1.0</Version>`); the protocol version is the const in `Configuration`. Both are bumped by the owner.
- **Dependencies:** pinned NuGet versions (Part II §1.3).
- **Baselines (git history):**
  - `060763b`: logger;
  - `112e923`: first network stack;
  - `cf62b99`: streaming and proxy removed;
  - `83da6bc`: working TLS;
  - `d49ca86`: manual refactor;
  - `5dacfa0`: message refactor;
  - `6493f5e`: client rework (HEAD).
- **Settings files:** each project has its own `appsettings.json`, copied to the output (`PreserveNewest`). The real secret must not be committed for production deployments.

---

# Part VIII — Coding Standard and Contributor Guide

These rules are binding for anyone (human or AI) changing the code.

## 1. Collaboration rules (most important)
1. **Do exactly what was asked.** Never rename, reorder parameters of, rewrite or refactor code the owner has edited unless they explicitly ask. Put objections and ideas in the reply as **questions**.
2. **When asked to "fix" a draft,** keep its methods, names, signatures, call structure and order; change only what's needed to make it work.
3. **Re-read files right before editing.** The owner edits between turns (often with IDE renames). Prefer targeted edits; never rewrite a whole file from memory.
4. **Discuss before changing the server `Connection`** or any protocol or security behaviour.
5. **Don't touch `Drafts/`.** Don't delete, fix or reuse anything there.
6. **Don't commit** unless asked. **Don't run the real apps**; use tests.
7. Allowed without asking: adding new files, adding wiring calls, config keys and references a requested feature needs.
8. Fix tests to fit approved code changes; don't change production code to make tests pass unless asked.

## 2. Style
- File-scoped namespaces; usings above the namespace; one class per file; folders = namespaces.
- **Member order:** constants, then public properties, then **constructors**, then public methods, then private and protected methods, then **private fields last**. Some existing files differ slightly; don't reorder them unless asked.
- `_camelCase` private fields; PascalCase for `static readonly` and constants; `var`.
- Block-bodied members; no braces on a single-statement `if`.
- `catch (Exception e)`: name a general exception variable **`e`**. (Specific types such as `ProtocolException exception` currently use other names; ask before renaming them.)
- **No comments in new code.** A short one-liner in the existing style is fine where something isn't obvious (e.g. why any certificate is accepted).
- Simple, professional, readable, not over-engineered. Short classes; inheritance where it fits; no class per variant when one generic class will do.
- Log messages: short; format `"what > detail"`; the server prefixes `"{0}: "` with `Marker`; the right level (Part IV §6); the placeholder count must match the arguments.

## 3. Design rules agreed so far
- Config classes contain **settings only**; build derived objects where they are used. (The server's `TlsOptions`/`CertHash` are the owner's own exception; leave them.)
- Keep the TLS and certificate code close to where it's used.
- A frame is built before taking the send lock; there is one `SendAsync` for all message kinds.
- The client raises `ProtocolException` only for server-sent codes (see Part IV §4).
- Messages that fit in 4 bytes use only the extension (e.g. `Error`).
- Validate headers before reading or allocating payloads on unauthenticated connections.
- Bounded resources: fixed slot tables, timeouts on every waiting phase.

## 4. Naming as it is (don't "fix" without asking)
`PackMesssage` (three s), `ProofChallange`, `ProtocolMissmatch`, `Common/Security.cs` holding class `Proof`, and the `MessageFactory.ProofChallange` method are the owner's names. Possible renames are listed in §IX.

---

# Part IX — Known Issues, Open Questions, Backlog

## 1. Review notes awaiting the owner's decision
| # | Item | Proposal |
|---|---|---|
| 1 | `new ProofChallange(proofSize, challengeSize)` and `MessageFactory.ProofChallange(challengeSize, proofSize, …)` take their ints in opposite orders | Align the order, or drop `proofSize` (it is always the HMAC size) |
| 2 | Log texts say "get" for "got", and `PayloadMessage.Unpack` logs "missmatch" | Fix the wording |
| 3 | `tls.RemoteCertificate == null` in the client is always false after a successful TLS handshake | Keep it as a guard or remove it |
| 4 | `catch (ProtocolException exception)` and `catch (SocketException exception)` | Rename to `e` for consistency? |
| 5 | `Common/Security.cs` holds `class Proof` (not static) | Rename the file to `Proof.cs`; make the class `static`? |
| 6 | The `PayloadMessage(header)` constructor doesn't copy the header into `_payload`, so `Frame()` of a *received* message has a zeroed header | Write the header in that constructor too (it matters only if received messages are ever re-sent or forwarded) |
| 7 | The server `HandshakeAsync` is `async void` | Keep (simple) or return a `Task` that `AgentServer` tracks |
| 8 | The proofs have no role labels (the earlier design had "client"/"server") | Safe today because the challenges are distinct and the agent proves first; adding labels is cheap defence-in-depth (protocol bump) |
| 9 | The heartbeat interval is configured separately on each side | Have the server send its interval during the handshake, or document it |
| 10 | Client `Server:Address` must be an IP (no DNS) | Support host names (`Dns.GetHostAddressesAsync`) |
| 11 | `ClientId` is never assigned (it stays `Guid.Empty` until set) | Design in M9: server-assigned vs self-generated |
| 12 | `Llama:BaseUrl` is read but unused | Used in M7 |
| 13 | In the server's last `catch (Exception e)`, a connection that was already accepted also gets `RejectAsync(UnexpectedError)` on a closed socket | Harmless; could skip sending when the socket is gone |
| 14 | The machine-id fallback logs its warning even when it reuses a stored `machine.id` | Wording/level |
| 15 | `Configuration._configFile` is stored but not used | Remove or expose |
| 16 | The server certificate is regenerated at every start | Fine (agents don't pin it); persisting it is optional |
| 17 | No CI pipeline | Add GitHub Actions: build and test on Linux, Windows and macOS |

## 2. Open questions for later milestones
- How to choose an agent: round-robin, least busy, or by model? Do agents advertise models (`Register` message)?
- API authentication: static keys from settings or a store?
- Should a reconnecting agent (same `ClientId`/machine) replace its old connection?
- Limits on concurrent streams per agent.
- Deployment: systemd or Windows service, logging to file?

---

# Part X — Decision Log (Architecture Decision Records)

| # | Date | Decision | Reason |
|---|---|---|---|
| D1 | 2026-11-11 | Agents connect out to the server; the server pushes requests down that connection | Agents may be behind NAT; only the server is public |
| D2 | 2026-11-11 | Self-signed server certificate; the agent accepts any certificate; trust comes from the shared secret | No PKI; simple deployment |
| D3 | 2026-11-11 | Channel binding: HMAC over the certificate hash plus the peer's challenge, both directions, agent first | Detects a man in the middle without sending the secret; the server is no oracle |
| D4 | 2026-11-11 | The agent verifies the server too | A fake server could push malicious jobs to agents |
| D5 | 2026-11-12 | Secret: any string; derived with a prefix and SHA-256; warn below 16 characters | Simple for operators; a stretched hash adds nothing against DDoS |
| D6 | 2026-11-12 | Defer the pre-TLS proof-of-work, challenge pools, per-IP limiter and allowlist | Build the core first; pools are weak (can be solved offline) |
| D7 | 2026-11-12 | Three projects (Core/Server/Client) plus Tests; scratch files moved to `Drafts/` | Clear separation; keep old code for review |
| D8 | 2026-11-12 | The agent always retries with exponential backoff; it resets after success | Self-healing agents |
| D9 | 2026-11-12 | No heartbeat echo; the agent notices a dead server by the TCP error | Simpler |
| D10 | 2026-12-02 | `AuthorisationCode` (prefix-hash of the secret) is sent pre-TLS as a cheap filter; separate `TlsCode` for the proofs | Early rejection before costly TLS; a leaked code doesn't break the proofs |
| D11 | 2026-12-02 | Configuration: an abstract base plus per-app subclasses; values read once in the constructor with defaults | Defaults in one place; settings separated by app |
| D12 | 2026-12-02 | Two fixed `SlotTable`s (pending, active), lock-free, O(n) search, callbacks for moves | Bounded resources; rare operation |
| D13 | 2026-12-02 | Error = a u16 HTTP-like code only, with `[Description]` text on both sides | Small frames; readable logs |
| D14 | 2026-12-02 | A busy server sends `ServerBusy`, half-closes, drains ≤ 1 KB without waiting, closes | The client can read the code instead of getting a reset |
| D15 | 2026-12-03 | Frame = `type u8 + extension u32 + size u16`; protocol and magic in the init extension | Check version and magic before parsing untrusted MessagePack |
| D16 | 2026-12-03 | Separate `InitTimeout` (first header) from `HandshakeTimeout` | Drop silent connections quickly |
| D17 | 2026-12-03 | Message classes: `Message` (empty), `PayloadMessage` (raw, single buffer), `PackMesssage` (MessagePack serializes itself in `Frame()`) | No class per variant; no extra copies |
| D18 | 2026-12-03 | One `SendAsync`; build the frame before the lock; write and flush can't be cancelled | Simplicity; never half-written frames |
| D19 | 2026-12-03 | Remove the not-yet-working request/proxy code; rebuild the server on accept → TLS → heartbeat only | Get the transport right first |
| D20 | 2026-12-03 | Unknown message types are logged, not fatal | Forward compatibility |
| D21 | 2026-12-03 | Both sides' code is called `Connection` (different apps), sharing `ConnectionBase` over a `Socket` | Symmetry; the socket preparation lives outside the connection |
| D22 | 2026-12-04 | The client `Connection` owns the handshake and listen (`RunAsync`); `Agent` only connects and retries | Clean split; less client complexity |
| D23 | 2026-12-04 | The client never raises `ProtocolException` itself and sends `Error` only for `AuthenticationFailed` | Errors stay server-authoritative |
| D24 | 2026-12-04 | Config holds settings only; client TLS options are built in `Connection` | Keep the certificate logic where it's used |
| D25 | 2026-12-04 | Every client handshake step uses the linked deadline token | Fixes a hang against a silent server (bug #1) |

---

# Appendix A — Glossary
| Term | Meaning |
|---|---|
| Agent / runner / client | The GPU-side process (`Heico.Client`) that connects to the server and runs inference through llama.cpp |
| Server | `Heico.Server`, the public endpoint that agents connect to |
| Pending / active | Server slot tables for connections still in the handshake and for verified agents |
| Marker | The server log prefix identifying a connection: `slot*` pending, `slot` active, plus the IP |
| Extension | The 4-byte, type-dependent field in every frame header |
| `AuthorisationCode` | The pre-TLS filter code derived from the secret |
| `TlsCode` | The HMAC key derived from the secret, used for the proofs inside TLS |
| Proof | `HMAC-SHA256(TlsCode, certHash ‖ challenge)` |
| Channel binding | Tying the authentication to the specific TLS session (here via the certificate hash) |

# Appendix B — File map
| File | Purpose |
|---|---|
| `Heico.Core/Configuration.cs` | Settings base, derived codes, machine id |
| `Heico.Core/Common/ProgressiveDelay.cs` | Doubling delay with min/max and reset |
| `Heico.Core/Common/Security.cs` | `Proof.Compute` / `Proof.Check` |
| `Heico.Core/Common/SlotTable.cs` | Lock-free fixed slot table |
| `Heico.Core/Logging/*` | Logger |
| `Heico.Core/Protocol/ConnectionBase.cs` | Socket/TLS stream, read and send, receive loop |
| `Heico.Core/Protocol/Message.cs`, `PayloadMessage.cs`, `PackMesssage.cs` | Message hierarchy |
| `Heico.Core/Protocol/MessageFactory.cs` | Builders for `Error`, `AcceptInit`, `AcceptProof`, `ProofChallange` |
| `Heico.Core/Protocol/MessageType.cs`, `PayloadAttribute.cs` | Wire type numbers and their classes |
| `Heico.Core/Protocol/ErrorCode.cs`, `ErrorCodeExtensions.cs`, `ProtocolException.cs` | Errors |
| `Heico.Core/Protocol/Messages/*` | `ClientInit`, `ClientInfo`, `ProofChallange` |
| `Heico.Server/Program.cs` | Entry point, self-signed certificate |
| `Heico.Server/ServerConfig.cs` | Server settings, TLS options, certificate hash |
| `Heico.Server/Router/AgentServer.cs` | Listener, accept loop, slot tables |
| `Heico.Server/Router/Connection.cs` | Server-side handshake, session, reject |
| `Heico.Client/Program.cs` | Entry point |
| `Heico.Client/ClientConfig.cs` | Client settings, client id file |
| `Heico.Client/Router/Agent.cs` | Connect/retry loop |
| `Heico.Client/Router/Connection.cs` | Client-side handshake, heartbeat, receive |

# Appendix C — Settings reference (`appsettings.json`)
| Key | App | Type | Default | Notes |
|---|---|---|---|---|
| `LogLevel` | both | `None/Error/Warning/Info/Debug/Verbose` | `Info` | Shipped configs use `Verbose` |
| `Server:Secret` | both | string | "" | Must be identical on both sides; < 16 characters → warning |
| `Server:Address` | both | IP | Any | Server: bind address. Client: server IP (no DNS yet) |
| `Server:Port` | both | int | 9093 | Out of range → default plus a warning |
| `Server:MaxPending` | server | int | 100 | Handshake slots |
| `Server:MaxAgents` | server | int | 100 | Active agent slots |
| `Server:InitTimeout` | server | TimeSpan | 00:00:02 | First header |
| `Server:HandshakeTimeout` | both | TimeSpan | 00:00:10 | Whole handshake; on the client also the TCP connect |
| `Server:HeartbeatInterval` | both | TimeSpan | 00:00:05 | Agent send period; the server drops after 2× |
| `Server:ReconnectMinDelay` | client | TimeSpan | 00:00:01 | Must be > 0 |
| `Server:ReconnectMaxDelay` | client | TimeSpan | 00:01:00 | Must be ≥ min |
| `Client:Name` | client | string | machine name | Shown in the server log |
| `Client:Type` | client | string | `Default` | Free-form machine type |
| `Llama:BaseUrl` | client | URL | `http://127.0.0.1:8080` | Used from M7 |

TimeSpan values use the `"hh:mm:ss"` format.

# Appendix D — Error codes (`Heico.Core/Protocol/ErrorCode.cs`)
| Code | Name | Description | Raised by / when |
|---|---|---|---|
| −1 | `Unknown` | Unknown error | Local only, for an undefined received code |
| 400 | `ProtocolError` | Unexpected or malformed message | Reserved, general |
| 401 | `InvalidAuthorisationCode` | Authorisation code is not valid | Server, init code mismatch |
| 403 | `AuthenticationFailed` | Shared secret verification failed | Server: client proof wrong. Agent: server proof wrong |
| 405 | `InvalidInitCode` | First message is not a ClientInit | Server, init header |
| 408 | `InitTimeout` | No ClientInit received in time | Server |
| 409 | `HandshakeTimeout` | Handshake not completed in time | Server |
| 410 | `HeartbeatTimeout` | No heartbeat received in time | Server, session |
| 411 | `InvalidInitSize` | ClientInit has no payload | Server, init header |
| 412 | `InvalidInitMagic` | Not a Heico client | Server, init header |
| 413 | `ProofNotReceived` | Expected a ClientProof | Server |
| 414 | `WrongChallengeSize` | Client challenge has a wrong size | Server |
| 422 | `DeserialisationError` | Message could not be decoded | `PayloadMessage.Unpack` |
| 426 | `ProtocolMissmatch` | Protocol version is not supported | Server, init header |
| 500 | `UnexpectedError` | Unexpected error | Server, any other exception |
| 502 | `ServerStopping` | Server is stopping | Server shutdown |
| 503 | `ServerBusy` | Server has no free handshake slots | Accept loop |
| 507 | `AgentLimitReached` | Server has no free agent slots | After the handshake |
| 508 | `InvalidType` | Message type mismatch | Default of `Unpack` |

New error: add an enum member in the right group (4xx peer fault, 5xx server state) with a `[Description]`.

# Appendix E — History
| Date | Event |
|---|---|
| 2026-10-22…27 | Repository, logger, version, client config, shutdown handling |
| 2026-11-11/12 | Security and protocol design sessions; plan with steps 1–8; steps 1–7 implemented by the assistant (Hello, auth handshake, streams, llama proxy; 120 tests) |
| 2026-12-02 | Configuration redesign; `ClientInit` and identity; `AgentServer` slot tables; error codes with descriptions; reject behaviour |
| 2026-12-03 | New frame format (extension field); message class simplification; `ConnectionBase` read and send API; non-working streaming and proxy code removed; TLS working; manual refactor of everything; tests regenerated |
| 2026-12-04 | Message refactor (`PackMesssage.Frame`, `Unpack`, `MessageFactory`); client rework (`Agent` + `Connection.RunAsync`); client error convention; deadline bug fixed with a regression test; 158 tests green; this document written |
