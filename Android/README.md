# Android MVP

The UI technology decision is documented in
[ADR 1: Retain the native Android UI](../docs/adr/0001-android-ui.md).

This Android-only .NET application reuses the existing sensor and session code.
It has Connect, Test, Create and Session pages. An active workout uses an Android
foreground service and a partial wake lock so it can continue while you switch
apps or lock the screen. Allow notifications to see the ongoing workout and tap
it to return to the app. The wake lock and notification are released when the
workout stops. Android or the user can still terminate the app; in that case a
ride cannot automatically resume, but the CSV is flushed during the ride.

Install the .NET 10 Android workload, Android SDK and Java dependencies, then
build with `dotnet build .\Android\ErgTrainer.Android.csproj`. For a standalone
installable APK, publish a signed release build. Connect the phone for debugging
or transfer the signed APK to it.

On the phone, grant Nearby devices permission on the Connect page, scan and
select each device. On Test, try the four-beep sound alongside Spotify or test
an ERG target with a connected Tacx FE-C-over-BLE trainer.

On Create, enter a name and add blocks with durations in seconds and watt
targets. A duration can be a whole number or a product such as `60*5` for
300 seconds. Tap a block to select it; duplicate it or hold and drag it onto
another block to change the order. Save the workout locally or export a copy through Android's file picker;
Google Drive can be selected if its document provider is available. Open saved
workouts on Create or Session. Each local save creates a new copy.

On Session, start a valid ERG workout after connecting a trainer that supports
Tacx FE-C-over-BLE control. The first target must be accepted before the clock
starts. **Next block** skips the rest of the current block and sends the next
target; it is available while running, except on the final block. Skipped time
does not count as riding time. Pause keeps the current target; stopping, finishing or disconnecting can
also leave the last target in effect. The app stops on trainer disconnection
or a rejected block command. It does not yet reconnect during a workout.

Each ride saves a workout snapshot and records timestamped telemetry in a CSV,
flushed approximately once per second. Saved ride filenames are listed on the
Session page and can be exported to a document provider. Rides are also
exportable as TCX using **Export saved ride for Garmin (TCX)**. Choose a
saved ride and a destination, then select the exported file on
[Garmin Connect's import page](https://connect.garmin.com/app/import-data).
TCX distance is estimated from recorded speed and active elapsed time; calories
are zero because the app does not record them. Workouts and rides are
kept in app-private storage: uninstalling the app or clearing its data removes
them, so export copies you want to keep. Google Drive backup is optional, as
described below. Session audio cues and simulation workouts are not implemented.

BLE control, recording, export and the sound mix must be verified on the physical
phone, trainer and heart-rate monitor. During a workout, switch apps and lock the
screen across a block transition; return to check elapsed time and resistance,
then inspect the saved CSV for continuous telemetry. Begin with modest targets and check the
actual resistance: an accepted command alone does not prove it changed.

For USB debugging, enable Developer options and USB debugging on the phone,
connect it to the computer and approve the debugging prompt. Android's
`adb logcat` records crashes and FE-C command/status diagnostics under the
`ErgTrainer` tag. These diagnostics include trainer protocol packets; avoid
sharing unreviewed logs publicly.

## Google Drive backup

On Session, choose **Connect Google Drive** and approve access to enable a
one-way backup of all saved ride CSVs and workout snapshots into an app-created
`ErgTrainer` folder in your Drive. The app attempts sync when it opens, after a
ride stops, and when a workout is saved. It retries pending files when the app
is opened or you tap **Retry Drive sync**. Keep the app open while it syncs;
there is no background job. **Disable Drive sync** stops future attempts and
leaves existing Drive files untouched. You can also revoke access in your Google
account settings. Local recordings remain on the phone.

This backs up CSV and workout JSON, not FIT files, and does not upload to
Garmin Connect. Google Drive access requires Google Play services and an Android
OAuth client in a Google Cloud project with the Drive API enabled. Configure the
OAuth consent screen, add your account as a test user if required, and register
package `com.ergtrainer.mobile` with the SHA-1 fingerprint of the certificate
used to sign the APK. Debug and release signatures require separate registered
fingerprints. No client secret belongs in the application or repository.
A physical device and Google account are needed to verify authorization,
offline retry and the resulting Drive files.

For the complete personal-account setup, including the consent screen and APK
signing fingerprint, see the [Google Drive backup guide](../docs/guides/google-drive-backup.md).
