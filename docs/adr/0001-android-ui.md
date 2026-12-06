# 1. Retain the native Android UI for now

Status: accepted for the current Android-first application

Related: [issue #6](https://github.com/FerdivdKamp/bikeTrainerApp/issues/6)

## Context

The Android MVP targets .NET 10 for Android and builds its UI with Android
views in C#. It links the shared `Sensors` and `Sessions` source files. The
Windows application is a separate .NET 8 WinForms application. Android rides
currently pause when the app leaves the foreground; background execution is
tracked separately in [issue #11](https://github.com/FerdivdKamp/bikeTrainerApp/issues/11).

We want to learn from the MVP while developing an Android-first trainer app.
There is no current commitment to an iOS app or to replacing the Windows UI.

## Decision

Keep .NET for Android with native Android views for the next phase. Share
hardware-independent session logic and compatible sensor code where useful,
and keep platform lifecycle, device access and UI details in their respective
apps. This is a decision to retain the current UI, not a claim that MAUI cannot
support the product. Revisit it when another platform is a concrete goal or the
cost of maintaining the native UI becomes significant.

## Alternatives and trade-offs

| Concern | Native .NET for Android | .NET MAUI |
| --- | --- | --- |
| Android-first development | Retains the working screens and direct access to Android APIs; the team learns Android lifecycle and views. More screens mean more Android-specific UI to maintain. | Shared controls and navigation may help a larger UI, but adopting them now requires rewriting and retesting the existing screens and learning MAUI as well as Android. |
| Windows and iOS | Windows keeps its existing WinForms UI; an iOS app would need another UI and platform integration. | A MAUI UI can target Android, Windows and iOS, but the existing WinForms controls do not become MAUI controls. Replacing or maintaining Windows separately would be an explicit future choice. iOS still needs Apple tooling, testing and platform-specific work. |
| BLE, audio and lifecycle | Direct Android access makes platform behavior visible, with Android-specific implementation and maintenance. | Shared UI does not remove platform requirements. BLE behavior, audio mixing, permissions and lifecycle may need native code and physical-device testing. MAUI supports [invoking platform code](https://learn.microsoft.com/en-us/dotnet/maui/platform-integration/invoke-platform-code). |
| Background rides | Needs an Android lifecycle design independent of the screen. Android's [BLE background guidance](https://developer.android.com/develop/connectivity/bluetooth/ble/background) describes foreground services and their restrictions among the options. | The same Android restrictions apply; changing UI framework alone will not keep a ride running. Other platforms would need their own lifecycle design. |
| Tooling and delivery | Uses the Android workload, SDK and Java dependencies already documented by the MVP. Android builds and device tests remain necessary. | Adds MAUI workload and framework dependencies; each target needs suitable tooling, builds and testing. Shared UI does not eliminate per-platform deployment. |

## Consequences and migration

- Android UI code remains platform-specific, so a future second mobile UI may
  duplicate presentation work. Avoid coupling new session calculations to an
  Activity so they can be reused and tested independently.
- Background execution, reliable trainer control, recording and audio still
  require Android-specific implementation and physical-device validation.
- A later MAUI migration would create a MAUI project and rewrite the Android
  pages, then adapt lifecycle, permissions, BLE, audio, storage and recording
  integration. Preserve existing workout files and recordings and verify their
  compatibility before replacing an installed app. Shared models can be reused
  where their dependencies permit; do not assume the current Activity code can.
- Revisit before committing to iOS or replacing the WinForms UI, or when the
  ongoing cost of Android-only screen development justifies a small MAUI
  prototype. Compare a representative workout screen and device/lifecycle flow,
  including migration and physical-device testing effort, before deciding.
