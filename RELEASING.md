# Releasing

Versions follow [Semantic Versioning](https://semver.org/) and are derived from git tags (`vX.Y.Z`) on `develop`.
Version bumps and the [changelog](changelog.md) are derived from [Conventional Commits](https://www.conventionalcommits.org/).

## Commit messages

Commits on `develop`, and pull request titles (they become the squash-merge commit message), must look like:

```
<type>[(scope)][!]: <description>
```

| Commit                                   | Effect on the next release                |
|------------------------------------------|-------------------------------------------|
| `feat(calendar): show week numbers`      | minor version bump, listed in changelog   |
| `fix: prevent crash on empty calendar`   | patch version bump, listed in changelog   |
| `perf: render sub-panels concurrently`   | patch version bump, listed in changelog   |
| `feat!: ...` or a `BREAKING CHANGE:` footer | major version bump                     |
| `chore`, `ci`, `build`, `docs`, `refactor`, `test`, `style` | no release, not listed |

The *Conventional commits* workflow checks pull request titles and the commits pushed to `develop`.
Renovate and Dependabot are configured to use `chore(deps): ...` messages.

To check commit messages locally, enable the commit hook once per clone:

```bash
git config core.hooksPath .githooks
```

This also works on Windows: Git for Windows runs the hook with its bundled bash (Git Bash), also when committing from
Visual Studio, VS Code or GitHub Desktop.

## Creating a release

The *Release* job of the *CI* workflow ([release-please](https://github.com/googleapis/release-please)) keeps a release pull request open
that bumps `version.txt` and adds the upcoming changes to `changelog.md`. Review (and edit) it, then merge it. That:

1. tags the merge commit `vX.Y.Z`,
2. creates a GitHub release with the changelog entry as release notes,
3. publishes the Docker image as `X.Y.Z`, `X.Y` and `X` (and `latest`, as it is a build of `develop`).

To force a specific version, add a `Release-As: X.Y.Z` footer to a commit message.

## Versions of builds

* Release builds: `X.Y.Z`.
* Other CI builds (and the `latest` image built from `develop`): `X.Y.(Z+1)-dev.N`, N commits after the last release,
  see `.github/scripts/version.sh`.
* Local builds: the version in `version.txt`.

The version is the assembly (informational) version of the application, which Sentry also reports as the release.

## Docker images

The *CI* workflow builds the image once per commit and passes it as an artifact to the smoke test and the publish job,
so the published image is exactly the image that was tested.
Only images that passed the tests and the smoke test are published, to:

* Docker Hub: `atreyu/inkycal.server`
* GitHub Container Registry: `ghcr.io/atrejoe/inkycal.server`

| Tag                | Contents                                                |
|--------------------|---------------------------------------------------------|
| `latest`           | Latest build of `develop` (only `develop` is tagged `latest`) |
| `X.Y.(Z+1)-dev.N`  | Build of `develop`, N commits after release X.Y.Z       |
| `X.Y.Z`            | Release X.Y.Z                                           |
| `X.Y`              | Latest patch release of X.Y                             |
| `X`                | Latest release of major version X (no breaking changes) |
| `<branch>`         | Latest build of another branch, `/` replaced by `-` (e.g. `feature-redis`); never `latest` or a version |

Branches of Dependabot are not published: their workflow runs get no access to the registry secrets.

`develop` is also rebuilt nightly, to pick up updates of the base image. The rebuild gets the same tags as the build of
that commit (`latest` plus its version tags), replacing them.
