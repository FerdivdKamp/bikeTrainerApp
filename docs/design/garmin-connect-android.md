# Android activities and Garmin Connect (issue #8)

Research and implementation plan, 2026-12-06. A workout is the planned set of
blocks; a session is a performance of it; an activity is the recorded ride.

## Recommendation

Implement a user-initiated FIT Activity export from Android, then guide the user
through Garmin Connect's documented manual upload on a computer. Keep the CSV
and workout snapshot as local source data. This is a proposed implementation,
not an existing Android feature or a verified Garmin import. No Garmin account
should be needed to record or export a ride.

Garmin's [manual upload instructions](https://support.garmin.com/en-GB/?faq=Ht3ZP52Kju075uKvqTqu99&identifier=90675&tab=topics)
require a Windows or Mac computer and accept FIT, GPX or TCX activities, with
file-size and point-count limits. ErgTrainer's CSV is not a supported activity
import. Garmin documents Android sharing for [courses](https://support.garmin.com/en-US/?faq=wKuZXCaZRP4mWPX5aRz5h5),
but that is not evidence that the Connect app accepts shared activity files.
Do not promise a phone-only import without Garmin documentation and a real
end-to-end test.

The [developer program overview](https://developer.garmin.com/gc-developer-program/overview/)
lists personal pull access and business tiers; its [Activity API](https://developer.garmin.com/gc-developer-program/enterprise/activity-api/)
describes receiving activities already synced to Garmin, not uploading external
rides into Garmin Connect. Push delivery in that program is not evidence of an
inbound upload endpoint. Before proposing automatic sync, obtain written
confirmation from Garmin about a supported activity-upload API, eligibility,
authorization, limits and terms. There is no confirmed automatic route here.

## Garmin API investigation

Reviewed 2026-12-06 against public Garmin documentation; no developer account,
private API documentation or Garmin account was accessed and no upload was
attempted.

| Option | Documented direction and relevance |
| --- | --- |
| [Activity API](https://developer.garmin.com/gc-developer-program/enterprise/activity-api/) | After consent, activities already synced to Garmin are delivered to the partner as summaries or files. Its ?push? delivery describes data going to the partner; the public description does not establish an endpoint for ErgTrainer to upload completed FIT activities. |
| [Training API](https://developer.garmin.com/gc-developer-program/enterprise/training-api/) | Publishes planned workouts and training plans to Garmin Connect and compatible devices. It could be relevant to transferring a plan in a future feature, but does not document uploading the completed activity recorded by ErgTrainer. |
| [Personal API](https://developer.garmin.com/gc-developer-program/personal/personal-faq/) | Gives an individual access to their own Garmin data; Garmin's [overview](https://developer.garmin.com/gc-developer-program/overview/) calls it pull-only. The public activity file example is a download. It does not establish completed-activity upload. A personal key is exchanged for a 24-hour OAuth token and is not suitable for sharing in the app. |
| [Developer Program](https://developer.garmin.com/gc-developer-program/enterprise/program-faq/) | Includes Starter and Enterprise tiers and permits individual developers to request access. Garmin says detailed integration documentation follows approval and its APIs use OAuth 2.0. Availability, fees, app eligibility, permitted transfer direction, and a completed-activity endpoint must be confirmed for this use case. |
| [FIT SDK](https://developer.garmin.com/fit/get-the-sdk/) | Encodes and validates a file locally. It is not a Garmin Connect upload or authorization API. |

Garmin's public [program agreement](https://developerportal.garmin.com/sites/default/files/Garmin%20Connect%20Developer%20Program%20Agreement.pdf)
uses general language about users uploading data through licensee applications.
That suggests asking Garmin about such a capability, but does not identify a
completed-activity endpoint, grant access, or prove that this project is eligible.
Do not infer that upload is impossible either: the detailed partner documentation
is not publicly available. Existing unofficial clients describe web upload
endpoints; they are not evidence of a supported developer integration.

If asking Garmin, describe a personal Android indoor-cycling app with local
completed FIT Activity files and ask: (1) is there a supported partner or
personal API to upload these activities into the user's Connect account;
(2) what program, approval, fees, scopes, OAuth flow and application review
apply; (3) what formats and metadata are required; (4) how are duplicate
uploads, retries, rate limits and errors handled; and (5) may this app run
without a hosted backend? Request a link to the current applicable terms.
Do not submit an application or agree to terms without the account owner's
participation.

## Google sign-in and Health Connect

A Google identity or Gmail address does not itself grant Garmin API access.
Garmin authorization and permission to use an upload endpoint would still be
required. Let Garmin's own authorization screen offer any supported sign-in
options; the public research did not establish that Google sign-in is offered
for this flow.

[Garmin says Health Connect sharing is one-way](https://support.garmin.com/lv-LV/?faq=JToBEy0jfe6pIygark2Ui5):
Garmin Connect writes data to Health Connect and does not read data from it.
Writing an ErgTrainer ride to Google's Health Connect therefore does not get it
into Garmin Connect. A separate Health Connect integration might help users
view their data in other apps, but it does not solve issue #8.

Google Drive may help transfer an exported FIT file from phone to computer via
the existing Android document picker. The user must still initiate Garmin's
manual import; Google authentication does not turn it into automatic Garmin
sync. An Android browser upload is unverified; Garmin's published instructions
specify a Windows or Mac computer.

## Strava as a separate destination

Strava has a documented [activity upload API](https://developers.strava.com/docs/uploads/):
with the user's `activity:write` authorization, submit a FIT Activity file to
`POST /uploads` and poll the returned upload ID until processing succeeds or
fails. An accepted submission is not yet a completed activity. Set the trainer
flag for an indoor ride, and use a stable local activity identifier as
`external_id`; handle duplicate errors and uncertain responses rather than
assuming that this field alone guarantees idempotency. Validate the actual
fields and charts with a test ride.

This can put a ride on Strava, but is not a bridge to Garmin Connect. Garmin
says its [Strava connection](https://support.garmin.com/en-HK/?faq=4uYoMd5zEt22rg0iehnro9&tab=topics)
sends activities from Garmin to Strava, while Strava-created activities do not
sync back to Garmin. Manually importing the FIT file into Garmin remains the
documented route; account linking does not establish reverse activity sync.
Avoid uploading separately to both services without considering whether a
subsequent Garmin-to-Strava sync would create or reject a duplicate.

[Strava's setup guide](https://developers.strava.com/docs/getting-started/)
says a subscription is required to create an API app, which initially permits
only the developer's own account; its dashboard describes an option to expand to
10 athletes, with further access subject to review. Verify current requirements
before registration. The upload permission also allows editing activities
visible to the app, so explain the permission and ask only for what is needed.

The [OAuth documentation](https://developers.strava.com/docs/authentication/)
supports Android authorization via Strava or a browser, but its documented
token exchange and refresh use a client secret. Do not embed that secret in a
distributed APK. Investigate an approved secure architecture, including whether
a backend is required, and Strava's webhook and deauthorization requirements
before implementing; keep tokens out of the repository. Provide explicit
consent, activity visibility controls, secure token storage, disconnect, offline
retry and clear processing/error states. A Google sign-in option, if Strava
itself offers one during authorization, does not remove Strava's OAuth consent.

The [changelog](https://developers.strava.com/docs/changelog/) announces a new
API base URL available from 2027-01-04; verify the current migration guidance
when implementing. This is a separate possible feature, not part of issue #8's
Garmin upload outcome. No Strava account, API credentials or actual upload was
used in this investigation.

## Current state and data mapping

Android writes an app-private CSV with UTC timestamps, active elapsed seconds,
block number, telemetry, events and a workout snapshot filename. It flushes
roughly once per second and can export the CSV; uninstalling or clearing app
data removes private copies. Windows already has a FIT exporter and activity
journal, but Android's CSV schema and lifecycle differ. Inspect the existing
exporter's SDK dependency and platform compatibility before reusing its FIT
encoding; do not assume the Windows journal can simply be read on Android.

| Source | Proposed FIT Activity mapping | Constraints |
| --- | --- | --- |
| UTC timestamps | File, session, lap, record and timer-event timestamps | Preserve UTC; capture a trustworthy local offset separately if available, including sessions crossing offset changes. Do not infer it from today's time zone. FIT records have one-second resolution. |
| Active elapsed and pause/resume events | Timer events and total timer time; wall-clock start/end for elapsed time | Confirm behavior during disconnect, target-command pauses, app backgrounding and interrupted writes. Never count skipped workout time as riding time. |
| Power, cadence, speed, heart rate | Timestamped record fields in FIT units | Preserve missing values and sample gaps; do not fabricate measurements or GPS. Validate sensor freshness and units before export. |
| Block events and workout snapshot | Lap boundaries and optional workout metadata | Use actual transitions, including skipped blocks, rather than planned durations. Confirm what Garmin displays; do not promise workout names or instructions survive import. |
| Last valid rows after interruption | Optional explicitly marked partial export | Only export facts supported by the journal; distinguish a recovered partial ride from a completed one and never invent its end or pauses. |

Garmin's [FIT Activity specification](https://developer.garmin.com/fit/file-types/activity)
describes required messages and the distinction between an Activity and a
Workout file. Check the existing FIT SDK package and license for Android use;
validate the output with the official SDK.

## Implementation slices

1. **Audit and fixtures.** Document CSV event semantics, time-zone availability,
   sensor freshness, background pauses and crash behavior. Create sanitized
   deterministic fixtures for complete, paused, disconnected, skipped-block,
   missing-sensor and interrupted rides. Preserve all existing files; define
   what cannot be reliably reconstructed from older CSVs.
2. **Portable conversion.** Extract or reuse only hardware-independent FIT
   encoding where appropriate. Convert a selected CSV and its snapshot without
   modifying either. Write a new uniquely named FIT file, report malformed or
   incomplete input, and keep the original if conversion fails. Encode timer
   and lap boundaries from actual events, with documented limitations.
3. **Export and guidance.** Offer an explicit Android document-picker export
   with a clear FIT filename and a link or instructions for Garmin's computer
   upload. Explain transfer from phone to computer, that import is user-driven,
   and that repeated imports may create duplicates; record local export status
   only as such, never claim Garmin accepted the activity. Do not require
   sign-in, silently transmit data, overwrite exports, or delete recordings.
4. **Validation.** Decode fixture exports with the official FIT SDK and compare
   timestamps, elapsed versus timer duration, missing values and laps. On a real
   phone and trainer, export a ride and manually import it with a test Garmin
   account; check date/time, indoor cycling, power, cadence, speed, heart rate,
   pauses, partial rides and duplicate behavior. Record observed limitations.
5. **Revisit integration only if supported.** If Garmin confirms an upload API,
   design a separate change covering program approval, user consent, OAuth and
   revocation, secure token storage, idempotency, offline queue and retry,
   failure reporting and deletion/privacy terms. Do not automate website login
   or collect Garmin passwords. Confirm success with Garmin before labeling an
   upload complete.

Open decisions: exact recovery rules for unfinished CSVs, whether the existing
exporter and package run on Android, whether original time-zone offsets are
available, and whether Garmin supports any direct third-party activity upload
or phone-only activity import. These are gates to verify, not assumptions.
