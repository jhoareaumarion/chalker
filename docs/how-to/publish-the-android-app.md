# Publish the Android app

CI publishes the app by itself (#1069): a merge to `main` that changes what the app ships (`app/`, `seed/`, the design system) becomes a version, tagged `app-vX.Y.Z`, with a [GitHub release](https://github.com/jhoareaumarion/chalker/releases) that holds its signed bundle (`.aab`), then goes to the internal testing of Google Play. **Chalker is installed from Google Play, and only from there**: the bundle cannot be installed by hand, and the release holds no APK. Two things need the operator, once each: [the upload key](#1-create-the-upload-key), and later [Google Play](#3-connect-google-play). Until they are there, the run on `main` stays green, says « The Android app is not published » and signs nothing.

| | Pull request | `main` |
| --- | --- | --- |
| Application | `eu.hoareaumarion.chalker.test`, « Chalker test », brown icon | `eu.hoareaumarion.chalker`, « Chalker » |
| Signed with | a key made in the run and lost with it | the upload key below; what phones install, with [Google's key](#two-keys) |
| Where | the artifact `chalker-test-pr-<n>.apk` of the CI run, 14 days | Google Play, which receives the bundle of the GitHub release |

« Chalker test » lives beside the real app, with its own data. Uninstall the previous one before trying another: their keys differ.

## 1. Create the upload key

### Two keys

| Key | Who keeps it | What it signs |
| --- | --- | --- |
| Upload key | us: `chalker.p12`, and CI | the bundle sent to Google Play, which refuses one signed with another key |
| App signing key | Google, which creates it (the default of Play App Signing) | what Play installs on the phones |

A phone only accepts an update signed with the same key as the installed app: that is Google's key. So the SHA-256 of the installed app is **not** that of `chalker.der`. Whatever checks the certificate of the app takes the one on the page Play app signing of the Play Console.

**What it costs**: leaving Google Play one day would mean another key, so every phone would uninstall Chalker, which erases its data, then restore a backup.

### Create it

Keep the file and its password in the password manager, and a second copy offline: GitHub never shows them again.

Choose the password in the password manager (letters and digits, 30 of them). `keytool` asks for it: it is never on the command line.

```sh
mkdir -m 700 ~/chalker-android-key && cd ~/chalker-android-key
jdk() { docker run --rm -it --user "$(id -u):$(id -g)" -v "$PWD:/key" -w /key eclipse-temurin:21 "$@"; }

jdk keytool -genkeypair -keystore chalker.p12 -storetype PKCS12 -alias chalker \
  -keyalg RSA -keysize 4096 -validity 36500 -dname CN=Chalker
jdk keytool -exportcert -keystore chalker.p12 -alias chalker -file chalker.der
```

`chalker.p12` is the secret. `chalker.der` is its certificate, which is public.

## 2. Give it to CI

The secrets live in the GitHub environment `android-release`, which only runs on `main` can use: a pull request cannot read them, even one that changes the workflow. **Create the environment before the secrets, with its limit**; CI refuses to sign when the limit is missing.

```sh
repo=jhoareaumarion/chalker
gh api --method PUT "repos/$repo/environments/android-release" --input - <<'JSON'
{"deployment_branch_policy": {"protected_branches": false, "custom_branch_policies": true}}
JSON
gh api --method POST "repos/$repo/environments/android-release/deployment-branch-policies" -f name=main -f type=branch

base64 -w0 chalker.p12 | gh secret set ANDROID_KEYSTORE --env android-release --repo "$repo"
gh secret set ANDROID_KEYSTORE_PASSWORD --env android-release --repo "$repo"   # asks for it
gh variable set ANDROID_CERT_SHA256 --env android-release --repo "$repo" --body "$(sha256sum chalker.der | cut -d' ' -f1)"

gh workflow run ci.yml --repo "$repo" --ref main   # publishes the first version
```

Once both copies of the key are safe, delete the folder: `rm -r ~/chalker-android-key`.

## 3. Connect Google Play

Needs the Play developer account, validated (#1034).

### Create the app

1. In the Play Console, create the app « Chalker » (app, free).
2. Open Test and release > Testing > Internal testing, and create a release.
3. For Play app signing, keep the default: Google creates the app signing key and keeps it. `chalker.p12` is never given to Google.
4. Upload `chalker-X.Y.Z.aab` of the latest GitHub release and roll the release out. Google takes the key of this first bundle as the upload key. The first bundle goes by hand, because the API cannot create an app.
5. Check, on the page Play app signing, that the SHA-256 of the upload key certificate is that of `sha256sum chalker.der`.
6. Add the testers (100 at most) and send them the link.

The GitHub releases `app-v0.1.0` to `app-v0.1.7` also hold an APK, signed with `chalker.p12`. A phone that installed one cannot update from Play: make a backup in the app, uninstall it, install it from Play, restore.

### The warning about debug symbols

Google Play warns on a bundle: « This App Bundle contains native code, and you've not uploaded debug symbols ». **It is expected, and it blocks nothing**: there is no file to upload (#1237).

- The only native code is `libsqlcipher.so`, the encrypted database. Its author publishes it without symbol table or debug sections, and [the releases](https://github.com/sqlcipher/sqlcipher-android/releases) and Maven Central offer no symbols. So `ndk.debugSymbolLevel` would have no debug information to take from it, and we do not build the library ourselves.
- A crash inside it shows in Google Play without source lines. Chalker's own code is not concerned: the bundle holds its R8 mapping.
- To check again with another version of SQLCipher, unpack its `.aar` and run `readelf -SW jni/*/libsqlcipher.so`: a `.symtab` or a `.debug_info` section would mean there are symbols to send.

### Fill in the Data safety form

Google Play shows it on the page of the app. The form is in the Play Console, Monitor and improve > App content > Data safety. It must say the same as « Confidentialité » (`/privacy`, #1138): change both together. An app that is only in internal testing is exempt from the section; a closed test is not ([Google](https://support.google.com/googleplay/android-developer/answer/10787469)). The definitions below are from that page, read on 2026-12-26. The words of the form may differ a little.

On App content > Privacy policy: `https://chalker.hoareau-marion.eu/privacy`. Google wants the link there and in the app ([source](https://support.google.com/googleplay/android-developer/answer/9859455)): it is in Profil.

| Question | Answer | Why |
| --- | --- | --- |
| Does your app collect or share any of the required user data types? | Yes | The account: see below |
| Is all of the user data collected by your app encrypted in transit? | Yes | The app allows no request without encryption (`network_security_config.xml`) |
| How can users create an account? | The app does not allow it | The operator [invites](invite-an-athlete.md) them; the sign-in page creates none. If the form asks where the accounts come from: outside the app, by invitation |
| Do you provide a way for users to request that their data is deleted? | Yes | The address to write to is on the privacy page; the app deletes its backups itself. For a link: the address of the privacy page |
| Independent security review | No | There was none |

**Data types.** Tick these six, and no other:

| Type | Collected or shared | Ephemeral | Required | Purposes |
| --- | --- | --- | --- | --- |
| Personal info > Email address | Collected | No | Optional | Account management |
| Personal info > User IDs | Collected | No | Optional | App functionality, Account management |
| App activity > App interactions | Collected | No | Optional | Analytics |
| Personal info > Name | Collected | No | Optional | App functionality |
| App activity > Other user-generated content | Collected | No | Optional | App functionality |
| App info and performance > Diagnostics | Collected | No | Optional | App functionality |

- **Email address, User IDs**: the sign-in page that the app opens and the internal identifier of the athlete, in each request. Optional, since the app works without an account (« a user has control over its collection and can use the app without providing it »). The identifier that Polar and Withings give for the athlete also passes through the relay, in memory only.
- **App interactions**: the server logs each request, with the identifier, for 14 days. Google has no purpose for finding faults but « Analytics », whose definition includes « to diagnose and fix bugs or crashes ». Nothing measures how athletes use the app.
- **Name, other user-generated content, diagnostics**: « Signaler un bug » (#1134), only when the athlete sends one: the server adds their name, the report holds their text, the versions and the model of the phone, and the diagnosis if they add it. The name of a movement that the athlete adds is user-generated content too, sent without their name (#1390): optional, since nothing leaves without an account.
- **Nothing is shared**: the report becomes an issue in a private repository on GitHub, a service provider that Google does not count as sharing, after an action of the athlete; no other data goes from the app to a third party. The athlete signs in to Polar and Withings on their own pages.

**What not to tick, and why**

| Type | Why not |
| --- | --- |
| Health info, Fitness info | On the phone, they are « only processed locally ». In a backup, they leave it « unreadable by you or anyone other than the sender and recipient as a result of end-to-end encryption », which is out of scope: only the athlete has the key ([the file](../reference/backup-file.md)). What comes from Polar and Withings arrives on the phone without passing through the server, and « collect » means « transmitting data from your app off a user's device » |
| Calendar events | The booked classes of Peppy (ADR [0072](../explanation/adr/0072-classes-booked-in-peppy.md)) are read and kept on the phone, « only processed locally ». In a backup they are encrypted end to end, as the rest of the logbook |
| Files and docs | A file that the athlete saves goes where they choose, not to Chalker |
| Crash logs | The app has no library for them. Google collects those of Android vitals itself, from users who [agreed to it](https://support.google.com/googleplay/android-developer/answer/9859174) |
| Device or other IDs | None is read. The in-app updates library of Google sends « device metadata » and the version of the app to Google Play ([its data safety](https://developer.android.com/guide/playcore/in-app-updates#data-safety)); Google names no identifier there |

Look at the form again when the app sends something new: the whiteboard photo would add a type.

### Declare the notification of a run

A run goes on in a notification with the phone locked (#1122). The app needs a [foreground service of the type `specialUse`](https://developer.android.com/develop/background-work/services/fgs/service-types#special-use) for it, as no other type is a timer, and Google reads why before it accepts the app. In the Play Console, open Monitor and improve > App content > Foreground service permissions once a bundle with the service is uploaded. Paste these answers under « Special use »:

- **Use case** (« Other »):

  > Workout timer started by the user

- **Description**:

  > Chalker guides a strength or CrossFit session step by step. When the user taps "Commencer" (Start), a foreground service shows the current step in an ongoing notification: the set to do, or the rest or workout interval with its countdown. It alerts the user by sound and vibration when the countdown ends. The notification has buttons to pause, resume, add 15 seconds, skip a rest, or mark a set as done, which work from the lock screen. The phone is usually locked on the gym floor between two sets. The service only starts from this tap while the app is open. It stops when the user saves or leaves the session. It uses no network and collects nothing.

- **Impact if the task is deferred or interrupted by the system**:

  > Rests last from 30 seconds to 10 minutes and must end on time. If the start is deferred, the user locks the phone and sees no countdown. If the service is interrupted, the end of the rest is not signalled: the user rests too long, or misses the start of an interval in the middle of a workout. WorkManager and inexact alarms can be several minutes late in Doze, and cannot keep a countdown and its buttons up to date. No other foreground service type covers a timer.

- **Video**: a link that anyone can open, such as an unlisted video on YouTube. Record it on a phone, with a made-up session and no personal notification on screen:
  1. Open Chalker, a planned session, then « Lancer », « Commencer ». Accept the notifications if they are asked for.
  2. Tap « Série terminée »: the rest begins. Go to the home screen, open the notifications, and show the countdown.
  3. Lock the phone, wake it, and press « Pause », « Reprendre » and « + 15 s » on the lock screen.
  4. Let the rest end with the phone locked: the sound must be heard.
  5. Open Chalker from the notification, which shows the same step, then leave the session: the notification goes.

The other permissions of the run (`POST_NOTIFICATIONS`, `WAKE_LOCK`, `POST_PROMOTED_NOTIFICATIONS`) have no form. If Google refuses the type, tell it in an issue before changing anything: the type `health` is the one to look at next, and it asks for a permission of its own.

### Let CI upload

GitHub proves to Google which job is running ([Workload Identity Federation](https://github.com/google-github-actions/auth#indirect-wif)), so there is no password to store or renew. In [Cloud Shell](https://shell.cloud.google.com), with the Google account of the Play Console:

```sh
project=chalker-play-$RANDOM   # a project id is unique in the world
gcloud projects create "$project" && gcloud config set project "$project"
gcloud services enable androidpublisher.googleapis.com iamcredentials.googleapis.com sts.googleapis.com
gcloud iam service-accounts create play-upload --display-name="Chalker CI"
gcloud iam workload-identity-pools create github --location=global
gcloud iam workload-identity-pools providers create-oidc chalker --location=global --workload-identity-pool=github \
  --issuer-uri=https://token.actions.githubusercontent.com \
  --attribute-mapping="google.subject=assertion.sub,attribute.repository_id=assertion.repository_id" \
  --attribute-condition="assertion.repository_id=='1483633576' && assertion.environment=='android-release' && assertion.ref=='refs/heads/main'"

account="play-upload@$project.iam.gserviceaccount.com"
pool="projects/$(gcloud projects describe "$project" --format='value(projectNumber)')/locations/global/workloadIdentityPools/github"
gcloud iam service-accounts add-iam-policy-binding "$account" --role=roles/iam.workloadIdentityUser \
  --member="principalSet://iam.googleapis.com/$pool/attribute.repository_id/1483633576"
echo "PLAY_SERVICE_ACCOUNT=$account"; echo "PLAY_WORKLOAD_PROVIDER=$pool/providers/chalker"
```

`1483633576` is the number of this repository on GitHub, which survives a change of name.

In the Play Console, Users and permissions > Invite a new user: the address `PLAY_SERVICE_ACCOUNT`, no account permission, and for the app Chalker alone « View app information (read-only) » and « Release apps to testing tracks ». It can then never publish to production.

Last, on the workstation, with the two values above, which are not secret:

```sh
gh variable set PLAY_SERVICE_ACCOUNT --env android-release --repo jhoareaumarion/chalker --body "<value>"
gh variable set PLAY_WORKLOAD_PROVIDER --env android-release --repo jhoareaumarion/chalker --body "<value>"
```

The next version goes to Play. Without these two variables the job `app-play` is skipped; delete one to stop the uploads.

## Versions

- **Number.** Each change is the next patch. For a minor or a major, raise `version` in `app/package.json` in the pull request: the next version is never below it. Never `!` or `BREAKING CHANGE`, which would change the version of the site.
- **Important version.** The app only offers an update that is marked important (#1072). To mark one, a commit of the pull request has this line of its own in its message:

  ```
  App-Update: important
  ```

  CI then publishes the version with the update priority 5 of Google Play, 0 otherwise. It cannot be changed once published. A phone that skips the version still gets the offer with the next one: Google Play counts every version since the installed one.
  To see the offer without a version in the store, « Chalker test » has Google's stand-in, on a phone connected with `adb`. It accepts the update by itself. `works` can be `network` or `full`, for a download that fails:

  ```sh
  adb shell am force-stop eu.hoareaumarion.chalker.test
  adb shell am start -n eu.hoareaumarion.chalker.test/eu.hoareaumarion.chalker.MainActivity --es update works
  ```
- **Nouveautés.** The page of the app holds, for each version, the `Changelog:` lines of its pull requests ([ADR 0033](../explanation/adr/0033-changelog-from-pull-requests.md#the-android-app-1113)). A version without a line is not listed; the installed version is named at the top all the same.
- **Notes on Google Play.** The same lines are the release notes of the version, in French (`fr-FR`), and there is nothing more to write (#1274). Over the 500 characters of Google Play, the first lines are kept and the last one leads to « Nouveautés »; a version without a line says « Corrections et améliorations techniques ». Google Play shows the notes of the latest version only; the GitHub release of each version opens with its own (#1277).
- **A failed run** can be started again as often as needed: a commit keeps its version, and what is already published is left as it is.

## When something is lost or leaked

| | What to do |
| --- | --- |
| The password or the secrets in GitHub are to be replaced, same key | `jdk keytool -storepasswd -keystore chalker.p12`, then the `gh secret set` commands of step 2 again |
| The upload key is lost or leaked | Reset it: nobody loses anything, since the phones only know Google's key. Create a new one (step 1), then in the console Play app signing > Request upload key reset, with the file from `jdk keytool -exportcert -rfc -keystore chalker.p12 -alias chalker -file upload.pem`. Then step 2 with the new key, fingerprint included. Uploads are refused until Google accepts the new key. A leaked key alone publishes nothing: an upload also needs access to the Play Console |
| Someone else may upload to Play | Remove the service account from Users and permissions in the Play Console |
