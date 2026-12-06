# Release

How to cut a release of this plugin, from the version number to the manifest every server reads.

| Channel | Repository URL | Released by | Version |
| :--- | :--- | :--- | :--- |
| Stable | `https://repo.siphonophore.org/stable` | Publishing the draft release, as below | `JJ.JJ.F.B` |
| Unstable | `https://repo.siphonophore.org/unstable` | **Release Unstable**, every Friday or by hand. See [Unstable Build](#unstable-build) | `JJ.JJ.YYYY.N` |

The stable channel lists only stable releases, and the unstable channel lists only unstable builds.

## Versions

A version is `JJ.JJ.F.B`.

| Part | Means | Raise it when |
| :--- | :--- | :--- |
| `JJ.JJ` | The Jellyfin version the release targets, such as `12.4` | The plugin moves to a new Jellyfin version |
| `F` | The feature release | The release adds or changes behavior a user will notice |
| `B` | The bug release within that feature | The release only fixes bugs |

Raising a part sets every part after it to `0`. The first release is `12.4.0.0`. From there, a feature release raises `F` by one and sets `B` to `0`, and a fix raises `B` by one.

## Branch

A feature release is cut on `unstable`, then **Sync Branches** with `promote` moves `main` to it. A bug release is cut on `main`, and the sync carries it to `unstable`. See [branches.md](branches.md).

## Before the Release

1. **Stolon.** When the release needs a Stolon change, release Stolon first with its **Release** workflow, then raise `Siphonophore.Stolon` in `Jellyfin.Plugin.Bract/Jellyfin.Plugin.Bract.csproj` and delete any local copy Stolon replaces. Wait until GitHub Packages serves the version, and never release against a local package. Raise Stolon on a branch, and merge it once every check below has passed on it. To build locally when GitHub Packages answers `401`, as it does for a token without `read:packages`, download the same package from the Stolon release with `gh release download v<version> -p '*.nupkg' -D <folder>`, and restore once with `dotnet restore --source https://api.nuget.org/v3/index.json --source <folder>`. Keep the Stolon checkout that the JS tests read on the same tag.
2. **Stored data.** When the shape of the configuration, `logos.json`, or an exported template changed, check that a file written by the last release still loads, with a test that reads one.
3. **Build.**

    ```bash
    dotnet build
    ```

4. **Tests.**

    ```bash
    dotnet test
    ```

    ```bash
    node --test 'Jellyfin.Plugin.Bract.Tests/js/*.test.mjs'
    ```

5. **Package.** Build the zip the way the release does, and install it on a test server.

    ```bash
    ./build.sh
    ```

    Open every tool, save each one, and generate an image from **Edit Images**. Every check must run on the commit that is released. Run them again after any later change.

6. **Demo images.** The **Render Demo Images** workflow renders the images in `docs/examples/` and commits the ones that changed to `unstable`, on every push there that changes a style, a template, or the bundled fonts. Check its last run passed, since a template that fails to render fails it, pull its commit, and look at the images that changed before the release is set. See [testing.md](testing.md#demo-render).

7. **Artwork.** The build downloads the installed plugin's image from `brand/bract/catalog.png` in the Siphonophore repository, and the catalog, docs, and README load theirs from the same folder. Change the artwork there, never in this repository.
8. **Docs.** Every page describes this release. Retake the screenshots with the kit in [tools/screenshots](../tools/screenshots/README.md), any whose subject changed and all of them when the Stolon version changed. Update [Versioning](../docs/Versioning.md) when how releases are numbered or published changed, and [Architecture](../docs/Architecture.md) when how a poster is drawn changed.

    ```bash
    mkdocs build --strict
    ```

9. **Guides.** Fold anything the release taught into the guide in `skills/` it belongs to.
10. **Review.** Run [review.md](review.md) over everything since the last release.

## Set the Release

Edit `build.yaml`.

1. Set `version` to the new version.
2. Replace the whole `changelog` with this release's entries. Each release lists only its own changes. See [documentation.md](documentation.md#release-notes) for how to write them.

    * List what changed since the last stable release, not since the last unstable build. A fix for a bug only unstable builds had stays out, and so does a feature added and removed again between two stable releases.
    * Check each line against the code, such as a route or a setting the feature needs.
3. Say in `changed` when a setting's default or meaning changed, so a user knows to look at their designs.
4. Name the Stolon version in `developer` when it changed, such as "Uses Siphonophore.Stolon 12.4.32", with what it replaced locally.
5. Keep `description` and `overview` true for this release. The Siphonophore `plugins.json` holds the catalog's own copy, so update both together.

Commit it on its own.

```bash
git commit -am "Set the release to 12.4.0.0"
```

```bash
git push
```

## Publish

1. **Draft.** The **Create/Update Release Draft** workflow builds the zip and writes a draft release named `v<version>` with the changelog as its notes. It runs on `main` only. Draft builds run one at a time, so a push and a manual start that overlap build one after the other.
2. **Check.** Wait until no draft build is queued or running, since each one replaces the zip. Then open the draft on GitHub. The notes must match `build.yaml`, and `bract-<version>.zip` and its `.md5` must be attached.
3. **Release.** Publish the draft. The **Publish Plugin** workflow tells the Siphonophore repository, which rebuilds both manifests from this repository's releases and commits them. Pull that repository before committing `plugins.json` there. Without a `SIPHONOPHORE_DISPATCH_TOKEN` secret the manifests list it on their next scheduled rebuild, within six hours. To list it at once, start **Publish** in the Siphonophore repository by hand. A draft build never replaces the assets of a published release.
4. **Pull.**

    ```bash
    git pull
    ```

5. **Verify.** The stable URL redirects to the manifest file, which is cached for up to five minutes after the manifest commit. Read it with `curl -L` and check that the release heads the plugin's versions. On a test server, add `https://repo.siphonophore.org/stable`, install the release from the catalog, restart, and open each tool.

## Unstable Build

**Release Unstable** publishes the `unstable` branch as a pre-release, which only the Siphonophore unstable manifest lists. It runs every Friday at 15:00 UTC, and by hand from the Actions tab on any day.

* The version is the Jellyfin version, the year, and a count, `JJ.JJ.YYYY.N`, such as `12.4.2026.1` and then `12.4.2026.2`. Each build takes the last one's count plus one, and the count starts at 1 each year. Each unstable build sorts after every stable release and after the builds before it.
* Only published pre-releases with a zip count, so a failed run takes no number.
* The run sets that version in `build.yaml` for its own build only. Nothing is committed.
* The notes list the commits since the last unstable build.
* A Friday run skips when the newest unstable build already holds the branch's last commit.
* Releases are immutable once published, so the run builds into a draft and publishes it after the zip is in. A draft left by a failed run is filled and published.

## Workflows

The Siphonophore plugins run the same workflow files, line for line. Each file reads the plugin's name from the repository, so a change is copied to every plugin repository unchanged. The docs publish from the repository's default branch. Check a change with `actionlint` before pushing it.

## When a Release Is Wrong

* Never edit or reuse a published version. Fix it in a new bug release.
* When a release breaks servers, publish the fix as the next bug release at once.
* When the manifest entry itself is wrong, run **Publish Plugin** by hand with the release tag after fixing the cause.

## Checklist

* [ ] The version follows `JJ.JJ.F.B`, and later parts are `0`.
* [ ] Stolon is released and referenced, with local copies deleted.
* [ ] A configuration, `logos.json`, and a template from the last release still load.
* [ ] `dotnet build`, `dotnet test`, and the JS tests pass on the released commit.
* [ ] The zip from `./build.sh` was installed on a test server and every tool was opened.
* [ ] The last **Render Demo Images** run passed, and the images it changed were looked at.
* [ ] Docs, screenshots, Versioning, and Architecture describe this release.
* [ ] The guides in `skills/` hold what the release taught.
* [ ] `mkdocs build --strict` passes.
* [ ] The changelog lists only this release, in the four keys.
* [ ] The draft matches `build.yaml` before it is published.
* [ ] The manifest commit is pulled.
