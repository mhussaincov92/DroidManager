# Technical decision: native Windows UI and application language

**Decision:** use C# / .NET 10 / WPF for the Windows application. Do not use WebView2, Electron or an embedded browser.

## Why WPF

DroidManager is intentionally a Windows desktop tool. It needs a dense but navigable package list, device selector, progress reporting, file dialogs, confirmations and a local backup library. WPF provides standard controls with Windows UI Automation support and a mature data-binding model. This reduces the amount of custom accessibility code we would otherwise have to maintain.

The core parsers and backup model remain outside the WPF project so they can be tested without starting the UI.

## What we learned from the supplied examples

### trypsynth/taskmon

Taskmon is a Zig application built directly on Win32 controls and Windows system libraries. It avoids the Visual Studio/Windows SDK dependency in its build by using Zig's bundled Windows headers. It adds accessible descriptions to plain Win32 controls through oleacc's `IAccPropServices` annotation service; the source comments explain that screen readers consume these properties through MSAA and the MSAA-to-UIA proxy.

This is a valuable example of lean, native Windows engineering. We should borrow its principle—standard controls first, add explicit accessible properties where required—not copy its low-level GUI framework. A package manager has more complex tables, dialogs, progress and data workflows than a small process monitor.

### trypsynth/paperback

Paperback has a shared Rust reading engine, uses wxWidgets through wxDragon for its desktop app, and contains Windows UI Automation tests that launch the real GUI and inspect what UI Automation reports. That testing discipline is directly relevant to DroidManager.

However, Paperback's current Windows build instructions and CI explicitly install the Microsoft WebView2 SDK. DroidManager's requirement is to avoid WebView2 and browser-hosted UI, so we should not reuse its Windows desktop stack.

## Accessibility engineering commitments

- Use normal WPF controls wherever possible.
- Give every control a correct accessible name and useful help text.
- Set live-region properties and raise live-region notifications for asynchronous status changes.
- Keep keyboard focus predictable through refresh, navigation and modal operations.
- Add Windows UI Automation integration tests that inspect control type, name, help text, focusability, table headers and state changes.
- Manually test complete workflows with NVDA. Automated UIA assertions do not replace a real screen-reader pass.
- Where a standard WPF control cannot expose the required semantics, investigate a small, isolated UI Automation peer or provider enhancement. Do not build a custom control just for appearance.

## Reconsideration criteria

Revisit the UI technology only if WPF cannot expose a required accessibility pattern or if packaging/runtime requirements become unacceptable. A language change by itself is not a goal. Rust may be useful for a future portable core, but adding a Rust/C# interop boundary now would increase complexity without a demonstrated benefit.
