# Context-Aware Action Engine — Next Tasks & Roadmap

The following enhancements are identified for subsequent iterations (V2 and beyond):

## 1. Deep Browser Extension Bridge (V2)
- Create lightweight Native Messaging host extensions for Edge and Chrome.
- Allows Orbit to extract current tab URL, page title, selected DOM node, and metadata with 0ms latency even when browser accessibility tree is deactivated.

## 2. On-Screen OCR Fallback for Non-UIA Windows (V2)
- Integrate Windows Media OCR (`Windows.Media.Ocr.OcrEngine`) for legacy software, scanned PDFs, or remote desktop/Citrix windows where UI Automation text patterns are unavailable.
- User can trigger a rectangular screen clip around cursor to extract text directly into Orbit's text context engine.

## 3. Custom Contextual Rules Builder (V2)
- In the Orbit Dashboard, allow power users to define custom regex matchers:
  - *Git Commit Hash* -> Context actions: `git show <hash>`, Open in GitHub commit view.
  - *IP Address / Hostname* -> Context actions: Ping, Traceroute, SSH terminal.
  - *JSON / XML Payload* -> Context actions: Format JSON, Validate Schema, Copy as Minified.
  - *Color Hex / RGB* -> Context actions: Color picker preview, Convert to HSL/RGBA.

## 4. Multi-File Batch Operations (V3)
- Add batch rename templates (`{name}_{date}.{ext}`).
- Native zip/archive compression and decompression actions.
- Checksum verification against `.sha256` files.
