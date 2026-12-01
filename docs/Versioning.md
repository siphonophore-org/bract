# Versioning

Releases use a four part version, `JJ.JJ.F.B`. It matches the supported Jellyfin version, followed by the plugin's own feature and bug count.

```
12.4.0.0
└┬─┘ │ └ 0 = Plugin bug release within that feature
 │   └─── 0 = Plugin feature release
 └──────── 12.4 = Jellyfin version this build is released for
```

| Part | Raised when | Then |
| :--- | :--- | :--- |
| `JJ.JJ` | The plugin moves to a new Jellyfin version | `F` and `B` start at 0 |
| `F` | A release adds a feature or changes behavior | `B` starts at 0 |
| `B` | A release only fixes bugs | Nothing else changes |

Bract needs Jellyfin 12.4.

## Stable Releases

`build.yaml` holds the version, and `build.sh` reads it from there. `build.sh` packs `dist/bract-<version>.zip` with its `.md5` checksum and a bundled `meta.json`.

* Every push to `main` builds the zip into a draft release for that version, through `changelog.yaml`. When that version is already published, the workflow raises `B` by one and commits `build.yaml`.
* Publishing the draft by hand makes it a stable release.
* `publish.yaml` then tells the Siphonophore repository, so its manifests list the release.

The stable channel is `https://repo.siphonophore.org/stable`.

## Unstable Builds

The unstable channel, `https://repo.siphonophore.org/unstable`, lists only test builds of the `unstable` branch, and the stable channel lists only stable releases. `release-unstable.yaml` publishes a test build every Friday at 15:00 UTC, and by hand from the Actions tab. A Friday run skips when the newest test build already holds the branch's last commit. A test build's version is the Jellyfin version, the year, and a count that goes up by one with each build, `JJ.JJ.YYYY.N`, such as `12.4.2026.1` and then `12.4.2026.2`. It sorts after every stable release, so a server on the unstable channel always takes the newest test build.

## What a Release Keeps

A release reads what the one before it stored.

| Stored | Where |
| :--- | :--- |
| Settings, designs, and profiles | `Jellyfin.Plugin.Bract.xml` in Jellyfin's plugin configurations folder |
| Logo designs | `logos.json` in the `bract` folder under Jellyfin's data path |
| Uploaded fonts | `fonts` in the same `bract` folder |

The `frame-pool` and `preview-assets` folders beside them hold working files, which the plugin makes again when it needs them.
