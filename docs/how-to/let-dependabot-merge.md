# Let Dependabot merge its updates

The workflow `dependabot-merge.yml` enables auto-merge on the pull requests of Dependabot; GitHub merges them once the required checks pass. It needs a token of the owner. Without it, the workflow leaves a notice in its run and does nothing.

| Pull request | Who merges it |
| --- | --- |
| Only patch or minor updates | GitHub, once the checks pass |
| Only new digests of Docker images, same tags | GitHub, once the checks pass |
| At least one major update | The owner |
| An update whose type cannot be read | The owner |

A merge that changes the site releases and deploys it, like any other merge to `main`.

## 1. Create the token

A merge made with the `GITHUB_TOKEN` of the workflow would not start CI on `main`: nothing would be released. The token must therefore be the owner's.

1. On GitHub, open Settings > Developer settings > Personal access tokens > Fine-grained tokens, then [Generate new token](https://github.com/settings/personal-access-tokens/new).
2. Name it `chalker dependabot merge`, and choose an expiration date.
3. Repository access: « Only select repositories », `chalker` alone.
4. Repository permissions, « Read and write » for these three, nothing else (GitHub adds « Metadata: read » itself):
   - **Contents**, to merge;
   - **Pull requests**, to enable auto-merge;
   - **Workflows**, because the updates of GitHub Actions change the files of `.github/workflows/`.

## 2. Save it as a Dependabot secret

A run started by Dependabot cannot read the Actions secrets, only the Dependabot secrets. In the repository: Settings > Secrets and variables > **Dependabot** > New repository secret, named `DEPENDABOT_MERGE_TOKEN`. Or:

```sh
gh secret set DEPENDABOT_MERGE_TOKEN --app dependabot --repo jhoareaumarion/chalker   # asks for it
```

## 3. Check it

The workflow runs when Dependabot opens or updates a pull request. For one that is already open, comment `@dependabot rebase` on it; when it is already up to date, `@dependabot recreate`. The run « dependabot merge » must end without a notice, and the pull request must show that auto-merge is enabled.

## When the token expires

The step « Enable auto-merge » fails, and the pull requests stay open. Generate the token again on its page and save the new value under the same name.

## The cooldown

`.github/dependabot.yml` proposes a version only 7 days after its publication, so that a version withdrawn soon after its release is never merged. Two limits:

- Security updates do not wait.
- The images of `mcr.microsoft.com`, the only ones of the `Dockerfile`, do not wait either: Dependabot reads publication dates from Docker Hub only, and proposes the image when it does not know its date.
