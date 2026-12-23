<img src="https://raw.githubusercontent.com/siphonophore-org/siphonophore/main/brand/bract/banner.svg" alt="Bract: Part of the Siphonophore project" width="100%">

A Jellyfin plugin that generates custom artwork for videos and folders in your Jellyfin library. It makes posters, thumbs, backdrops, and text logos for series, seasons, episodes, films, standalone videos, collections, folders, and playlists, from frames it picks or posters already in the library, through designs you control.

## What It Does

* **Picks strong frames**, scoring several for each one kept and keeping out of black frames, letterbox bars, intros, and credits.
* **Draws designs in twelve styles**, each in landscape, portrait, and square, with a live preview of all three.
* **Draws text logos** from an item's name, filled with a color or with a frame from the show.
* **Profiles** pick which images each kind of item gets and which design draws each one.
* **Offers choices in Edit Images**, each from a different frame, and fills in missing images on a metadata refresh.

## The Name

A [bract](https://en.wikipedia.org/wiki/Siphonophorae) is a leaf shaped part of a siphonophore that covers and shields the members of the colony beneath it. Bract is the part of the colony that gives every item in a library its cover.

## Documentation

Installation, poster styles, design examples, and every setting are covered in the **[Bract documentation](https://bract.siphonophore.org)**.

Plugin repository URL for Jellyfin, from [Siphonophore](https://github.com/siphonophore-org/siphonophore), which also has an unstable channel:

```
https://repo.siphonophore.org/stable
```

The bundled fonts, Anton, Bebas Neue, Lora, Montserrat, Noto Sans, Oswald, Playfair Display, Poppins, and Roboto, are by their authors and licensed under the SIL Open Font License 1.1, with each family's license beside its files in `Jellyfin.Plugin.Bract/Assets/Fonts/`.
