# Orbit Context Privacy & Security Architecture

Orbit is strictly local-first. The Context-Aware Action Engine is designed from the ground up with defensive security, data privacy, and zero credential leakage.

## 1. Zero Cloud Transmission & Zero Telemetry
- All context classification, text parsing, URL sanitization, and cryptographic hashing take place purely on the local machine within the Orbit process boundary.
- No network requests, telemetry pings, analytics endpoints, or remote logging exist anywhere in Orbit.

## 2. Password & Credential Protection
- **`IsPassword` Attribute Inspection**: Before querying any text range, `UIAutomationTextContextProvider` inspects the focused element's `AutomationElement.IsPasswordProperty`. If the target element is marked as a password or secure input, extraction is immediately aborted.
- **Process Exclusion Blocklist**: Configured by default to exclude known password vaults and sensitive utilities (`keepass;keepassxc;1password;bitwarden;lastpass`). When these processes are in the foreground, context extraction returns immediately without probing memory or accessibility trees.
- **Configurable Exclusion List**: Users can add any corporate, medical, or security-sensitive executable names through the Settings dashboard.

## 3. Ephemeral In-Memory Context Snapshots
- `ContextSnapshot` instances are strictly held in volatile memory with a short Time-To-Live (`ExpiresAt` = 30 seconds).
- Snapshots are **never persisted** to SQLite, execution logs, or disk.
- Execution logs record only action type and timestamp, never selected raw text or URLs.

## 4. Bounded Resource Safeguards
- **Timeout Bounds**: All context providers enforce a cooperative `CancellationToken` linked to a bounded timeout (default 350ms, configurable). Slow COM calls or hung external apps will never freeze Orbit.
- **Character Truncation**: Text selections exceeding `ContextTextLengthLimit` (default 10,000 characters) are safely truncated to prevent memory spikes or UI lag during regex evaluation.
- **Disallowed Schemes**: URLs beginning with unsafe pseudo-schemes (`javascript:`, `file:`, `data:`) are treated as plain text rather than actionable links to prevent script injection or unwanted file execution.

## 5. Non-Leaking Center Hub UI
- The radial menu hub displays high-level category pills (e.g., `TEXT SELECTION`, `URL LINK`, `N FILES`), never printing the raw text on screen where shoulder-surfers or screen recordings could capture it.
