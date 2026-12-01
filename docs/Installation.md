# Installation

Bract needs Jellyfin 12.4.

## Add the Plugin Repository

1. Open Jellyfin and go to **Dashboard > Plugins > Repositories**.
2. Select **Add Repository**.
3. Enter this repository URL and select **Save**:

```
https://repo.siphonophore.org/stable
```

This is the stable channel. Test builds come from the unstable channel. See [Versioning](Versioning.md#unstable-builds).

## Install the Plugin

1. Open the **Catalog** page in the Plugins section.
2. Find **Bract** and select **Install**.
3. Wait for the installation to complete.

## Restart Jellyfin

Restart Jellyfin completely and wait for it to start.

## Check It Works

Open **Bract** from the dashboard menu, or go to **Dashboard > Plugins > Bract**. The Bract page opens on its **Dashboard** tool.

## Turn It On for a Library

Bract draws only for libraries that ask it to. In each library's settings, turn on **Bract** under **Image Fetchers** for the item types it should draw. The **Dashboard** tool's **Libraries** card counts the libraries that have it on.

## Coming From Artwork Generator

Bract carries Artwork Generator forward as its own plugin, so it starts with its own settings. [Import](SETTINGS.md#import) brings the settings, designs, logo designs, and profiles across in one file. Both plugins can stay installed while Bract is set up.

## Set a Published Server URI

Recommended if you pick artwork by hand in the **Edit Images** dialog.

The choices the plugin offers there are addressed by URL, and your browser loads their previews from that URL. When the server has no published address, the plugin falls back to `127.0.0.1`, which only points at the server from the server itself. Any browser on another device then shows broken previews, even though the images were generated.

To fix it, go to **Dashboard > Networking**, fill in **Published Server URIs** with an address your clients use to reach the server, then save and restart Jellyfin. For example:

```
all=http://192.168.1.10:8096
```

Use an address the server can also reach itself, such as its LAN address, since Jellyfin downloads the choice you pick from the same URL. If Jellyfin sits behind a reverse proxy, use the address clients use, including any base URL.

Leave the field empty if you only ever open Jellyfin on the server machine itself. The loopback fallback works there.

Next: [Poster Styles](Styles.md).
