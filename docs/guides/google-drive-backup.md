# Set up automatic Google Drive backup on Android

This guide connects ErgTrainer's Android app to **your own Google Drive** using
a Google Cloud project. A personal Gmail account can be used. The app backs up
saved ride CSVs and workout snapshots to an `ErgTrainer` folder; it does not
upload FIT files or sync to Garmin Connect. Rides also remain on the phone.

Google's Standard Tier for the Drive API is no-cost within its limits; you do
not need to enroll in the paid Scaled Tier for this setup. Drive storage counts
against your Google account's storage allowance. Google may change its console
or quotas; see its [Drive API quota and pricing guidance](https://developers.google.com/workspace/drive/api/guides/quotas).

The phone needs Google Play services, internet access and the Gmail account you
want to use. You also need the **SHA-1 fingerprint of the certificate that signed
the APK installed on the phone**. This fingerprint identifies the signing
certificate; it is not the private signing key. Debug and release APKs, or APKs
built on different machines, may use different certificates. Do not commit
fingerprints, keystores, tokens or credentials to this repository.

## 1. Create a Google Cloud project

1. Open [Google Cloud Console](https://console.cloud.google.com/) and sign in
   with your Gmail account. Complete any initial account setup Google asks for.
2. Open the project selector at the top and choose **New Project**.
3. Name it `ErgTrainer`. A personal Gmail account can usually leave the location
   as **No organization**. Choose **Create**.
4. After creation, use the project selector to select the new project. Keep it
   selected for all the following steps.

Google's [project creation guide](https://developers.google.com/workspace/guides/create-project)
explains the console if its layout changes. You do not need to activate a paid
trial or select the Scaled Tier for this personal setup.

## 2. Enable the Google Drive API

1. With the new project selected, open the [Google Drive API page](https://console.cloud.google.com/apis/library/drive.googleapis.com).
2. Check the project shown at the top, then click **Enable**. If it says
   **Manage**, the API is already enabled for that project.

## 3. Configure the consent screen

1. In the console menu, open **Google Auth platform**. If prompted, select
   **Get started**.
2. Enter `ErgTrainer` as the app name and choose your email as the support
   address. Select **External** for the audience, provide your contact email,
   review Google's terms, and finish creating the configuration.
3. Under **Audience**, keep the app in **Testing** and add your Gmail address
   under **Test users**. Use the same account on the phone when authorizing.
4. Under **Data Access**, add the scope
   `https://www.googleapis.com/auth/drive.file` and save. This lets the app
   work with files it creates or that you explicitly select; it is the scope the
   current app requests.

Google documents these screens in its [OAuth consent guide](https://developers.google.com/workspace/guides/configure-oauth-consent).
Google may display a testing or unverified-app warning for a personal project.
Review the displayed app and permissions before continuing. Test-mode
credentials can expire or require authorization again; reconnect in the app if
Google asks.

## 4. Register the Android app

1. Find the SHA-1 for **the APK actually installed on the phone**. If you have
   that signed APK on your Windows computer and Java's `keytool` is available,
   open PowerShell in the repository and run this example, replacing the path
   with the APK you installed:

   ```powershell
   keytool -printcert -jarfile .\Android\bin\Debug\net10.0-android\android-arm64\com.ergtrainer.mobile-Signed.apk
   ```

   Copy the `SHA1` value. If `keytool` is not on your PATH, use the `keytool`
   executable in the JDK used to build the APK. For other signing methods see
   [Google's certificate fingerprint guide](https://developers.google.com/android/guides/client-auth).
   Do not assume a newly built APK has the same signing certificate as the one
   installed on the phone.
2. In Google Cloud Console, open **Google Auth platform → Clients** and choose
   **Create client**.
3. Select **Android**. Use `ErgTrainer Android` as the name, enter package name
   `com.ergtrainer.mobile`, and paste the APK's SHA-1 fingerprint.
4. Choose **Create**. If an appropriate Android client already exists, confirm
   its package name and fingerprint match. A build signed with another key
   needs its own matching Android OAuth client.

See Google's [Android OAuth client instructions](https://developers.google.com/workspace/guides/create-credentials)
for current console labels. No client secret needs to be copied into the app.

## 5. Connect and verify on the phone

1. Open ErgTrainer, go to **Session**, and choose **Connect Google Drive**.
2. Select your test Gmail account and approve the requested access. Leave the app
   open while it syncs.
3. Check that the status says the saved rides and workouts synced, then open
   Google Drive and look for the app-created `ErgTrainer` folder. If there are
   no saved rides or workouts yet, save a workout or record a ride and retry.
4. Use **Retry Drive sync** after an offline failure. **Disable Drive sync**
   stops future attempts without deleting existing Drive files or local rides.

The app attempts backup when it opens, after a ride stops, and when a workout
is saved. Sync is not a background job. Google account settings also let you
revoke the app's access. Avoid clearing the app's data or uninstalling it before
exporting any local rides you want to keep.

## Troubleshooting

- **Authorization cancelled or app not registered:** confirm that the selected
  project has the Drive API enabled, and that its Android OAuth client matches
  both the package name and the signing SHA-1 of the installed APK. The app can
  report a Google registration failure as “authorization cancelled.”
- **Access blocked or account unavailable:** check that your Gmail account is a
  test user in the same project and select that account on the phone. Inspect
  Google's consent screen for any additional explanation.
- **Sync pending:** check the phone's internet connection and Drive storage,
  then retry with the app open. The app may show an HTTP status without the
  full Google error; do not share access tokens or unreviewed debug logs.
- **Different debug or release build:** obtain the fingerprint from that signed
  APK and add a matching Android client. Do not replace or delete an existing
  client just to register another signing key.

For a manual alternative that needs no project, use **Export saved ride** on
Session and select Google Drive in Android's document picker.
