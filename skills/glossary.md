# Glossary

The agreed name for every concept in this plugin. The UI, the docs, messages, and code use these words and no others.

* Use the **Term** in the UI, the docs, and messages.
* The **In Code** column names the type or member that holds it, when the code name differs.
* Never use a word from the **Not** column for the concept.
* Add a term here before it appears anywhere else. Rename it here first when it changes, then everywhere in the same commit.

## The Plugin

| Term | Meaning | In Code | Not |
| :--- | :--- | :--- | :--- |
| Bract | The plugin, its menu page, and its image fetcher in a library's settings | `Plugin`, `PROVIDER_NAME` | Artwork plugin, generator |
| Tool | One entry in the Bract page's sidebar, with its own page. **Dashboard**, **Designs**, **Logos**, **Profiles**, and **Settings** | `bractTools` | Tab, page, section |
| Dashboard | The first tool, whose cards sum up the libraries that draw with Bract, the designs, the logo designs, the profiles, and the fonts | `bract_dashboard` | Overview, home |
| Tab | A Sub Tab inside a tool, such as **Primary** under **Images** | `createSubTabs` | Tool |
| Stolon | The shared library every Siphonophore plugin is built on | `Siphonophore.Stolon` | |

## Items and Images

| Term | Meaning | In Code | Not |
| :--- | :--- | :--- | :--- |
| Item | A series, season, episode, film, video, collection, folder, or playlist the plugin draws for. A whole library is never one | `ArtworkSubject` | Media, entry |
| Kind | Which of those an item is, one row in the **Images** table | `ArtworkItemKind` | Type, category |
| Film | A movie. The **Images** row and the assignment list read **Movies** | `ArtworkItemKind.Movie` | |
| Video | A music video or home video that is neither an episode nor a film | `ArtworkItemKind.Video` | Clip, standalone file |
| Image | One picture the plugin makes for an item, as **Primary**, **Thumb**, **Logo**, or **Backdrop** | `ArtworkSlot` | Slot, artwork type |
| Primary | The main poster of an item | `ArtworkSlot.Primary` | Cover, main image |
| Thumb | A landscape image clients show in rows such as next up | `ArtworkSlot.Thumb` | Thumbnail |
| Logo | A transparent text logo drawn with a logo design | `ArtworkSlot.Logo` | Clear logo, wordmark |
| Backdrop | A frame from the video with no design | `ArtworkSlot.Backdrop` | Fanart, background |
| Shape | Whether an image is **Portrait**, **Landscape**, or **Square**. Square is always 1:1 | `ArtworkShape` | Orientation, format |

## Designs

| Term | Meaning | In Code | Not |
| :--- | :--- | :--- | :--- |
| Design | A named set of poster settings, edited in the **Designs** tool. Each draws every shape | `PosterConfiguration` | Configuration, config, template |
| Default design | The design an image falls back to when its design is gone. It cannot be renamed or removed | `IsDefault` | Base design |
| Style | The layout a design draws, such as Standard or Cutout | `PosterStyle` | Type, theme, mode |
| Template | A design exported to JSON, to share or import | | Preset, export file |
| Canvas | The picture under everything else, as set by **Canvas background** | `CanvasSource` | Background layer |
| Frame | One still taken from a video | | Screenshot, snapshot |
| Grid | A canvas tiled from several frames | `CanvasSource.Grid` | Collage, mosaic |
| Posters of its items | A canvas made of the posters of the items a group holds, as a Wall, a Fan, or a Row | `CanvasSource.Posters`, `PosterArrangement` | Collage, poster grid |
| Group | In code only, an item that holds others: a collection, folder, or playlist. A page names the three | `ArtworkItemKind.IsGroup` | Container, parent |
| Overlay | The color washed over the canvas | `OverlayColor` | Tint, filter |
| Palette colors | Takes the overlay colors from each image instead of the chosen ones | `PaletteDerivedColors` | Palette-derived, auto color |
| Show the logo | Draws the item's logo on a design, in the space the text leaves. Any style can show it | `ShowLogo` | Logo style, logo poster |
| When there is no logo | What a design shows in the logo's place for an item with no logo, nothing or a text logo | `LogoFallback` | Logo fallback, missing logo |
| Text logo design | The logo design from **Logos** that draws the name when an item has no logo | `LogoTextDesign` | Fallback logo, text logo style |
| Behind the logo, Behind the graphic | A drop shadow or a bloom drawn behind the logo or the static graphic, so it stands out from the picture | `Backing` | Backdrop, halo, underlay |
| Static graphic | An image file drawn on every poster of a design | `GraphicPath` | Watermark, overlay image |
| Title | The item's own name, the large line | `ShowPrimary`, `Primary*` | Primary text, heading |
| Subtitle | The smaller line, such as S01E05, SEASON 2, or 12 MOVIES | `ShowSecondary`, `Secondary*` | Secondary text, episode info |
| Safe area | The margin kept clear on every edge | `PosterSafeArea` | Padding, bleed |
| Element spacing | The gap kept between the logo, title, and subtitle | `ElementSpacing` | Margin |
| Live preview | The images at the top of the **Designs** and **Logos** tools, drawn from the settings on screen | `PreviewService` | Sample, demo |
| Preview as | The kind of item the design previews are drawn for | `PreviewKind` | Preview type |
| Component | A sample image a preview is drawn from, such as the sample poster shown under the logo preview when **Color from** samples it | | Asset, input image |

## Logos

| Term | Meaning | In Code | Not |
| :--- | :--- | :--- | :--- |
| Logo design | A named set of logo settings, edited in the **Logos** tool | `LogoConfiguration` | Logo config, logo template |
| Logo source | Which name of the item a logo shows | `TitleSource` | Name source |
| Sample name | The text the logo preview draws. It is never saved | | Demo text, test name |
| Letters filled with | What fills the letters, a color, a gradient, a metallic sheen, or for a logo a frame from the show | `LogoFill`, `TextFill` | Fill mode, texture |
| Color from | Where a color fill takes its color, the chosen color, the item's own art, or a palette picked by name | `LogoColorSource` | Color mode, sampling |
| Style, in Logos | The warp, letter spacing, small linking words, and effect that dress a logo's lettering, set under **Style** in the **Logos** tool. On a design, **Style** is the layout | `LogoWordArt`, `Lettering` | Styling, FX |
| Warp | How a logo's lettering bends, such as Arch or Wave | `LogoWarp`, `PathWarp` | Shape, curve, bend |
| Effect | A shadow, extrude, glow, or neon drawn with a logo's letters, a design's title or subtitle, or Cutout's cut letters | `TextEffect` | Filter, decoration |
| Small linking words | Words such as of and the, set small between the main words of a name | `SmallWords` | Stop words, minor words |
| Picked by name | A warp or palette chosen from the name, the same every time that name is drawn | `NamePicks` | Random, auto |

## Profiles

| Term | Meaning | In Code | Not |
| :--- | :--- | :--- | :--- |
| Profile | Which images each kind of item gets, which design draws each, and the items it applies to | `ArtworkProfile` | Rule, preset |
| Default profile | The profile every item not assigned elsewhere uses. It cannot be renamed or removed | `IsDefault` | Global profile |
| Assigned | An item listed under a profile. An item belongs to one profile at a time | `SeriesIds`, `MovieIds`, and the other id lists | Linked, mapped |
| Images | The **Images** tabs in the **Profiles** tool, one grid per image with a row per kind of item, each row turned on with **Generate** | `Slots` of `SlotAssignment` | Slot matrix, Images table |
| Generate | Makes an image whenever an item is missing it | `SlotAssignment.Enabled` | Enable, active |
| Second design, third design | Extra designs, or logo designs on Logo, that only add choices in **Edit Images** | `SecondaryDesignId`, `TertiaryDesignId` | Alternate design, fallback |

## Frames

| Term | Meaning | In Code | Not |
| :--- | :--- | :--- | :--- |
| Frame extraction | How frames are taken from a video and cleaned up, in the **Settings** tool | `FrameExtractionSettings` | Capture settings |
| Extraction window | The stretch of a video frames come from, set by **Extraction start (%)** and **Extraction end (%)** | `ExtractWindowStart`, `ExtractWindowEnd` | Range, span |
| Samples per frame | How many frames are scored for each one kept | `SamplesPerFrame` | Quality, sampling rate |
| Minimum samples per video, maximum samples per video | The fewest and most frames scored from one video | `MinimumSamplesPerVideo`, `MaximumSamplesPerVideo` | Floor, ceiling |
| Frame pool | The shared set of frames every image of one item draws from | `FramePoolService` | Cache, frame cache |
| Parallel extractions | How many frames are extracted at once, across every video | `ParallelExtractions` | Threads, workers |
| Reuse samples | Lets an item's images draw from overlapping frames | `ReuseSamples` | Share frames |
| Videos per parent | The most videos a series, season, collection, folder, or playlist takes frames from | `VideosPerParent` | Video limit |
| Media segments | Intros, outros, recaps, previews, and commercials a segment provider marks | `MediaSegmentType` | Chapters, markers |
| Letterboxing | Black bars on a frame, cropped off by **Detect letterboxing** | `EnableLetterboxDetection` | Black bars, borders |
| Fixed frame seed | A number that makes frame choice repeat | `FixedExtractionSeed` | Random seed |

## Fonts

| Term | Meaning | In Code | Not |
| :--- | :--- | :--- | :--- |
| Bundled font | A font family that ships inside the plugin, always available | `BundledFonts` | Built-in font, included font |
| Uploaded font | A .ttf or .otf file in the fonts folder, added with **Upload** in the **Settings** tool | `UploadedFontStore` | Custom font, user font |
| Server font | A font family installed on the server, the **Server** group in a font list | `FontSource.System` | System font, local font |
| Fonts folder | `fonts` in the plugin's data folder, `bract`, which holds the uploaded fonts | `UploadedFontStore.Folder` | Font directory |
| Opacity | How solid a color is drawn. A color the image gives shows only this, as a slider in percent | `bindColorField`, `setOpacityOnly` | Alpha, transparency |

## Jellyfin

| Term | Meaning | Not |
| :--- | :--- | :--- |
| Edit Images | Jellyfin's dialog for picking an item's images, where the plugin offers choices | Image editor, image picker |
| Choices | The images the plugin offers in **Edit Images** for one image | Candidates, alternates |
| Image Fetchers | The library setting where **Bract** is turned on | Image providers, metadata providers |
| Refresh | Jellyfin's metadata refresh, which makes any missing image a profile turns on | Scan, rebuild |
