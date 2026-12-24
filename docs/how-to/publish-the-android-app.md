# Publish the Android app

CI publishes the app by itself (#1069): a merge to `main` that changes what the app ships (`app/`, `seed/`, the design system) becomes a version, tagged `app-vX.Y.Z`, with a [GitHub release](https://github.com/jhoareaumarion/chalker/releases) that holds the signed APK, then goes to the internal testing of Google Play. Two things need the operator, once each: [the signing key](#1-create-the-signing-key), and later [Google Play](#4-connect-google-play). Until they are there, the run on `main` stays green, says « The Android app is not published » and signs nothing.

| | Pull request | `main` |
| --- | --- | --- |
| Application | `eu.hoareaumarion.chalker.test`, « Chalker test », brown icon | `eu.hoareaumarion.chalker`, « Chalker » |
| Signed with | a key made in the run and lost with it | the key below, never another |
| Where | the artifact `chalker-test-pr-<n>.apk` of the CI run, 14 days | the GitHub release, then Google Play |

« Chalker test » lives beside the real app, with its own data. Uninstall the previous one before trying another: their keys differ.

## 1. Create the signing key

**This key is the identity of the app.** A phone only accepts an update signed with it. Google cannot give it back, and GitHub never shows it again: keep the file and its password in the password manager, and a second copy offline.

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

## 3. Install the APK

On the phone, open the release `app-vX.Y.Z` on GitHub, download `chalker-X.Y.Z.apk` and open it. Android asks once to allow the browser to install apps. A later APK updates it and keeps the data.

In 2027 Android will require, everywhere, that apps installed outside a store come from a [verified developer](https://developer.android.com/developer-verification/guides). The Play account covers it: the console has a page « Android developer verification ».

## 4. Connect Google Play

Needs the Play developer account, validated (#1034).

### Create the app, with the same key

Google signs what Play installs, and by default makes a key of its own: a phone with the APK could then never update from Play without uninstalling, which erases the data. So give Google the key of step 1. It is possible only [before the first release in open testing or production](https://support.google.com/googleplay/android-developer/answer/9842756), and must be done **before anyone installs from Play**.

1. In the Play Console, create the app « Chalker » (app, free).
2. Open Test and release > Testing > Internal testing, and create a release. Do not roll it out yet.
3. Open the page Play app signing > Change key, choose « Provide a copy of your app signing key » for a Java keystore, and follow the instructions: the console gives a public key and a tool, `pepk.jar`, that encrypts the key for Google. Run it in `~/chalker-android-key` with the `jdk` function above, with `--keystore=chalker.p12 --alias=chalker`; it asks for the password.
4. Check that the SHA-256 of the app signing certificate is that of `sha256sum chalker.der`.
5. Upload `chalker-X.Y.Z.aab` of the latest GitHub release and roll the release out. Google takes the key of this first bundle as the upload key. The first bundle goes by hand, because the API cannot create an app.
6. Add the testers (100 at most) and send them the link.

**Then prove it on an Android 17 phone before a friend relies on the APK**: install an APK with some made-up data, then update it from Play. Google's documentation allows it, but does not say how a key brought by the developer combines with the new « quantum-ready » signature that Android 17 checks:

| | Allowed by the documentation |
| --- | --- |
| APK, then an update from Play | yes, [when the key is the same](https://developer.android.com/google/play/app-updates), or an ancestor of the new one ([v3.2](https://source.android.com/docs/security/features/apksigning/v3-2)) |
| Play, then an update by an APK | on Android 17, not if Google added its quantum-ready signature. Do not go back to the APK after Play |
| Google's own key instead | no update between the two: uninstall, so a backup and a restore |

A friend with the APK opens Chalker in the Play Store and installs it once from there; Play updates it afterwards.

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
- **A failed run** can be started again as often as needed: a commit keeps its version, and what is already published is left as it is.

## When something is lost or leaked

| | What to do |
| --- | --- |
| The password or the secrets in GitHub are to be replaced, same key | `jdk keytool -storepasswd -keystore chalker.p12`, then the `gh secret set` commands of step 2 again |
| The key is lost, and Google has it | Nobody loses anything on Play. Create a new key (step 1) as **upload key**: in the console, Play app signing > Request upload key reset, with the file from `jdk keytool -exportcert -rfc -keystore chalker.p12 -alias chalker -file upload.pem`. Then step 2 with the new key. The APK of the GitHub releases can no longer update an installed app: say so to whoever has it |
| The key is lost, and Google never had it | No update is possible any more. A new key, and every phone uninstalls and reinstalls: a backup first |
| The key leaked | Someone could sign a false Chalker that updates the APK of a friend. Reset the upload key as above, and in the console Play app signing > Upgrade key, then step 2 with the new key; everybody moves from the APK to Play |
| Someone else may upload to Play | Remove the service account from Users and permissions in the Play Console |

The upload key and the app signing key are the same here, although Google advises two: CI signs the APK, so the app signing key is in GitHub in any case, and a second one beside it would protect nothing. Once nobody installs the APK any more, reset the upload key to a new one and give CI that one alone.
