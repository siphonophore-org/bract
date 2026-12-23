# Bract Settings

Bract is one page with a sidebar of five tools. **Dashboard** shows what Bract draws for and with, **Designs** set how a poster looks, **Logos** set how a text logo looks, **Profiles** choose which images are made and which design draws each one, and **Settings** hold the plugin-wide options. Artwork is made for series, seasons, episodes, films, standalone videos such as music videos and home videos, collections, and folders. A whole library is never a target. It keeps the images Jellyfin gives it. Labels below match the configuration pages.

**Designs**, **Logos**, **Profiles**, and **Settings** each end with a full width **Save** bar. While the tool has changes that are not saved, the bar says so, and leaving the tool asks first. After a save it reads "Designs saved.", "Logo designs saved.", "Profiles saved.", or "Settings saved.".

Every color setting is a color picker that stores an ARGB hex value such as #66000000, where the first pair is the opacity. When the color comes from the image instead, under **Palette colors** or **Color from**, the setting shows only its opacity, as a slider in percent.

## Dashboard

The **Dashboard** tool opens first. It only reads, and has nothing to save.

* **Libraries**: how many libraries have **Bract** turned on under **Image Fetchers**, out of how many there are, with their names.
* **Designs** and **Logos**: how many designs and logo designs there are, split into the ones a profile draws with and the rest.
* **Profiles**: how many profiles there are, and how many kinds of item get each image.
* **Fonts**: how many font families there are, split into uploaded, bundled, and server fonts.

Select **Designs**, **Logos**, or **Profiles** to open its tool. **Fonts** opens **Settings**.

A card whose numbers could not be read says so, and the others still show theirs.

## Settings

The Settings tool, with Frame extraction opened.

![Settings](screenshots/Settings.png)

Bract is turned on per library, under **Image Fetchers** in that library's settings. The tool has three sections, **General**, **Frame extraction**, and **Fonts**, and the settings' **Save** bar is the last thing on the page.

### General

* **Choices in Edit Images**: how many choices to offer per image type when replacing an image from the Edit Images dialog, from 1 to 1000. The 1000 is only a safety ceiling against a mistyped value. Each one is rendered from a different frame and costs its own ffmpeg extraction, so higher values make the dialog slower to open. If the previews in the dialog are broken on other devices, set a published server address as described in [Installation](Installation.md#set-a-published-server-uri). An automatic metadata refresh keeps a single image of each type, so it renders only one, and only as many backdrops as the library keeps. An image with a second and third design draws each choice once per design. Rendered choices share a 256 MB memory cache, so a very high value can push the earliest ones out before one is picked. Default 10.
* **Edit Images cache (minutes)**: how long the choices rendered for the Edit Images dialog stay available, 5 to 1440. Until then, reopening the dialog or switching image type shows the same choices instead of rendering new ones, unless the settings or the item's images have changed. The dialog loads each choice by address, so one picked after this has passed cannot be downloaded and the dialog has to be reopened. They are held in memory, each with a small copy the dialog shows on its tile, up to 256 MB at once, oldest dropped first, and released as soon as they expire. Default 30.
* **Fixed frame seed**: leave empty to pick new frames on every refresh. Any whole number makes frame choice repeatable, so the same item always gets the same frames. Every image of one item, such as a season's poster, thumb, and backdrop, draws from the same shuffled set of frames, each starting at a different place in it. Default empty.

### Frame Extraction

How frames are taken from a video and cleaned up, for every poster and every backdrop.

* **Extraction start (%)** and **Extraction end (%)**: the stretch of each episode frames are taken from, skipping intros and credits. Default 20 and 80.
* **Videos per parent**: the most videos a series, season, collection, folder, or playlist takes frames from, 0 to 2000. 0 uses every video. Above 0, they are spread evenly across the whole of it, and a series or season keeps them in episode order. The plugin checks each file is on disk before using it, so a lower number makes generation faster on network storage. Changing it discards the frames already gathered. Default 0.
* **Samples per frame**: how many frames are scored for each one kept, 1 to 8. Every sample is its own extraction, so this multiplies the time frame extraction takes. Higher picks better frames. At 1 every frame taken is kept, with no choosing. Default 4.
* **Minimum samples per video**: the fewest frames scored from a film, video, or episode on its own, 1 to 64, so even a single image is chosen from several. It matters most for a refresh, which asks an episode for one to three frames. A series, season, collection, folder, or playlist ranks its videos' frames against each other, so each video there takes just **Samples per frame** for each frame asked of it. Default 8.
* **Maximum samples per video**: the most frames scored from one video in one go, 1 to 64. It caps a film with many choices. A minimum above it is lowered to it. Default 48.

  Changing any of the three discards the frames already gathered, so the next image uses the new numbers. A configuration from before these settings had a single **Sampling Rate**. Its Low, Medium, or High becomes the numbers it stood for: 2, 4, and 24; 4, 8, and 48; or 8, 16, and 64.
* **Parallel extractions**: how many frames are extracted at once, 1 to 8, across every video and every item being drawn. A film's samples are taken side by side, and a series, season, collection, folder, or playlist works on several episodes at once. Each extraction is still Jellyfin's own, with its HDR handling, and Jellyfin's **Parallel image encoding limit** still applies on top. The frames chosen are the same whatever it is set to, only quicker. Higher is faster on local storage with cores to spare. Lower it, down to 1, if network storage struggles to serve several videos at once. Default 2.
* **Reuse samples**: lets an item's poster, thumb, backdrop, and logo draw from overlapping frames. With 10 choices, the poster takes frames 1 to 10, the backdrop 2 to 11, the thumb 3 to 12, and the logo 4 to 13, so about 13 frames are extracted. Off, each image type takes its own block, so the poster takes frames 1 to 10, the thumb 11 to 20, the logo 21 to 30, and the backdrop 31 to 40. No two types then share a frame, at the cost of extracting about 40. With it off, a refresh that keeps one image of each type also gives each type a different frame, and fills backdrops to the library's limit after the others, so no backdrop repeats another type's frame. With it on, refresh backdrops beyond the first can share the thumb's and logo's frames. Default on.
* **Avoid media segments**: take no frame from inside an item's media segments, with two seconds to spare on either side of each. Segments come from a media segment provider plugin that is turned on for the library, so an item without any is unaffected and only the window above applies. When the segments cover the whole window they are ignored. Default on.
  * **Intros**, **Outros**, **Recaps**, **Previews**, and **Commercials**: the kinds of segment to avoid. Untick one to let frames come from it. Default all on.
* **Brighten frame (%)**: how much every extracted frame is brightened. Default 0.
* **Detect letterboxing**: crop black bars off an extracted frame. Default on.
* **Black threshold**: brightness below which a pixel counts as black. Default 25.
* **Detection confidence (%)**: percent of pixels that must be black to count as letterboxing. Default 85.

### Fonts

The fonts every design and logo design can use, with an upload for more. **Fonts** has an **Upload** bar of its own, apart from the settings' **Save** bar under it.

![Fonts](screenshots/Fonts.png)

The plugin bundles nine font families, so every server has good fonts even with none installed. They are always available, and they sit inside the plugin's own file, so nothing extra is installed.

| Family | Styles |
| :--- | :--- |
| Anton | Regular |
| Bebas Neue | Regular |
| Lora | Regular, Italic, Bold, Bold Italic |
| Montserrat | Regular, Italic, Bold, Bold Italic |
| Noto Sans | Regular, Italic, Bold, Bold Italic |
| Oswald | Regular, Bold |
| Playfair Display | Regular, Italic, Bold, Bold Italic |
| Poppins | Regular, Italic, Bold, Bold Italic |
| Roboto | Regular, Italic, Bold, Bold Italic |

* **Uploaded fonts**: the list of .ttf and .otf files in the fonts folder, each with its family, its style, and its file name. The family and style come from the font file, not from its name. The delete button removes the file after asking.
* **Upload**: drop or select one or more .ttf or .otf files of up to 20 MB each, then select **Upload**. A file that is not a TrueType or OpenType font, or that the plugin cannot read, is refused with the reason. A file with the same name replaces the one there. After an upload the bar reads "Fonts uploaded."

The fonts folder is `fonts` in the `bract` folder under Jellyfin's data path. A font copied there by hand is listed too.

The **Font** lists on **Designs** and **Logos** group the families under **Uploaded**, **Bundled**, and **Server**, and they show a new upload the next time the tool opens. A family name is looked up in that order, so an uploaded font replaces a bundled or installed font of the same name. A style a family lacks uses the nearest one it has. Italic keeps the slant before the weight, and a family with no italic uses its upright face of the nearest weight.

!!! info "Font licenses"
    The bundled fonts come from the [Google Fonts repository](https://github.com/google/fonts) and are licensed under the [SIL Open Font License 1.1](https://openfontlicense.org). Each family's license ships with its files in the plugin.

### Import

Brings in everything from Artwork Generator, the plugin Bract carries forward. **Import** sits below **Fonts**.

![Import](screenshots/Import.png)

1. In Artwork Generator 12.4.9.0 or later, open **Settings > Move to Bract** and select **Export for Bract**. The browser saves `artwork-generator-for-bract.json`.
2. In Bract, open **Settings > Import**, select **Choose a file**, and pick the export.
3. Confirm. Bract replaces its settings, frame extraction, designs, logo designs, and profiles with the ones in the file, and keeps each profile's assigned items.
4. Upload any uploaded fonts again under **Fonts**. Fonts are files of their own and are not in the export.
5. In each library's settings, tick **Bract** under **Image Fetchers**.

A file that is not an export is refused and nothing changes. So is a configuration the server cannot load.

## Profiles

The Profiles tool, showing a profile with two series assigned and the **Primary** images grid.

![Profiles](screenshots/Profiles.png)

* **Profile**: the list at the top picks the profile being viewed and edited. The default profile applies to everything not assigned to another one. It cannot be renamed or removed. **New**, **Rename**, and **Remove** manage the others.
* **Assigned items**: the items that use the profile, under the tabs **Series**, **Movies**, **Videos**, **Collections**, **Folders**, and **Playlists**. Type part of a name in the search box, such as **Search series**, and select a result to add it. Select an item's remove button to take it off. Items another profile holds are left out of the search, since an item belongs to one profile at a time. A profile can carry any mix of them. The default profile has no assigned items.
* **Images**: a tab for each image, **Primary**, **Thumb**, **Logo**, and **Backdrop**, each a grid with one row per kind of item that shows that image. Its columns are **Item**, **Generate**, and the image's design choices. Turn on **Generate** to make the image whenever an item is missing one. The design choices in that row are grayed out until **Generate** is on. Collections, folders, and playlists are off until ticked. A collection or playlist draws its frames from the videos it holds, and a folder from the videos beneath it, so one holding only photos or music gets nothing. Each uses its readable videos, up to **Videos per parent** when that is above 0. A design can draw the posters of their items instead, with **Canvas background** set to Posters of its items. One with neither frames nor posters is left with the artwork it has rather than given a blank image. The folders inside music, book, photo, and Live TV libraries are never drawn, and albums and music playlists keep the artwork Jellyfin gives them.
  * **Primary**: the main poster. Choose the **Shape**, Portrait, Landscape, or Square, then a **Design**. Series, seasons, movies, videos, and collections default to portrait. Episodes and folders default to landscape, and playlists to square. Any design can draw any shape.
  * **Thumb**: a landscape image, offered for every kind. An episode thumb is what many clients show in the next up and resume rows.
  * **Second design** and **Third design**: Primary, Thumb, and Logo can each name up to two more designs, where None means none. On Logo these are logo designs. The third is grayed out until a second is chosen, and clearing the second moves the third up. They only add choices to the Edit Images picker, where every design draws the same frames and each frame's versions sit side by side. Generating a missing image always uses the first design.
  * **Logo**: a transparent text logo for a series, a film, a video, a collection, a folder, or a playlist, drawn with the logo design picked under **Design**, with the second and third logo designs offered beside it in Edit Images. The grid notes that Jellyfin clients do not show a logo for seasons or episodes, so it has no rows for them.
  * **Backdrop**: a frame from the video with no design. For an episode it is also saved after its primary image is made, when the episode has no backdrop.
* **Backdrops**: **Aspect Ratio** sets the ratio a backdrop is cropped to, such as 16:9. How its frame is taken from the video is in Settings, under **Frame extraction**. Default 16:9.

Jellyfin only asks the plugin for series and season images in libraries where **Bract** is turned on under **Image Fetchers** for those item types in the library's settings.

## Designs

The Designs tool, showing a Brush design previewed as an episode.

![Designs](screenshots/Designs.png)

Every design draws every shape: landscape, portrait, and square. The profile decides which one each image uses, so a single design covers a portrait series poster and a landscape thumb without being set up twice. The live preview shows all three side by side. A square image is always 1:1 and always cropped.

Sizes are a percent of the poster's short side. A portrait image measures them against the average of its two sides instead, so text carries the same weight on a tall poster as it does on a wide one.

* **Design**: the list at the top picks the design being viewed and edited. Profiles pick designs by name. Removing one sends its images to the default design, and drops it wherever it was a second or third design. The default design cannot be renamed or removed.
* **New**, **Rename**, and **Remove**: manage named designs. A name is typed in a panel that slides in from the side.
* **Import** and **Export**: load a design from JSON as a new design, or save one to JSON. Each asks for a name the same way.
* **Live preview**: the design drawn in **Landscape**, **Portrait**, and **Square** against sample artwork. Select a preview to enlarge it. See [Live Preview](Preview.md).
* **Preview as**: what the previews show, **Series**, **Season**, **Episode**, **Movie**, **Video**, **Collection**, **Folder**, or **Playlist**.

What a design draws depends on the item. An episode shows its name as the title and a code such as S01E05. A season shows its own name as the title when it has one, and its season, such as SEASON 2 or S02, as the subtitle. A season with no name of its own moves that label up into the title. A film shows its year as the subtitle. A series, a collection, a folder, or a playlist shows only its name, unless the design picks a [subtitle](#subtitle) for it. Styles built around a number adapt. Cutout punches the series name itself out of the overlay, Numeral draws the name where the numeral would go, and Timeline drops its progress bar.

Split lays out landscape only, so its portrait and square images are drawn with Standard instead. The Designs tool says so under the previews.

## Poster

* **Style**: the layout. Standard, Bloom, Brush, Cutout, Fade, Frame, Frosted glass, Numeral, Split, Striped, or Timeline. Any of them can show the item's logo, set under [Logo](#logo). A design saved with the Logo style opens as Standard with the logo shown. Default Standard.
  * Timeline draws a season progress bar. It needs the season's episode count, so the bar renders full when the count is unknown, and it does not refresh on its own as more episodes are added to an airing season.
  * Striped draws its sash from the overlay colors. The main band uses **Band color** and the pinstripes use **Pinstripe color**.
* **Text position**: where the title and subtitle sit, Top, Center, or Bottom. Left on Design default, each style keeps the placement it was built around. On Frame it is shown as **Title edge**. Cutout, Fade, and Striped do not offer it, since their text is part of the artwork rather than a block laid over it. Default Design default.
* **Text alignment**: which side the title and subtitle are pulled to, Left, Center, or Right. Left on Design default, each style keeps the side it was built around, which is the center for most and the left for Brush and Timeline. Cutout offers it for the title under its lettering, though the lettering itself stays centered. Striped, Fade, and Frame do not offer it, since their text rides a sash, runs sideways up an edge, or is already placed along a border. Default Design default.

### Frame (Style is Frame)

On this design the shared **Text position** is shown as **Title edge**, since the two lines take opposite edges rather than sitting together.

* **Title edge**: which edge of the border the title takes. The subtitle takes the other one. Default top.
* **Lone subtitle takes the title edge**: an item with no title of its own, such as a season named after nothing but its number, puts its subtitle where the title would go, so an item with one line looks the same whichever line it has. Off, the subtitle keeps its own edge and the title's is left empty. Default on.

### Outline (Style is Cutout or Brush)

* **Outline**: draw a contrasting outline around the cut-out shape, which is the subtitle for Cutout and the brush stroke for Brush. Default on.

### Cutout (Style is Cutout)

* **Type**: what the cutout shows. Code such as S01E05, or Text spelled out. Default Code.

## Canvas

* **Canvas background**: the poster's base image. Extract frame from video, Grid of extracted frames, Use series backdrop, Posters of its items, or No background. Seasons and series extract from their own episodes. Default Extract frame from video.
* **Grid frames**: how many frames a grid holds, 2 to 16. They are tiled as evenly as their number allows, and a short last row is centered. Default 4.
* **Grid gap (%)**: the space between the frames, as a percent of the poster's short side. Default 2.
* **Arrangement**: how the posters of a collection, folder, or playlist are laid out, shown when the canvas is Posters of its items. Wall fills the canvas with rows of posters, Fan spreads them like a hand of cards with the first in front, and Row sets them side by side across the middle, overlapping when they would be too small. A fan and a row sit on a dark, blurred enlargement of the first poster. Default Wall.
* **Number of posters**: the most posters shown, 2 to 24. An item holding fewer shows fewer. Default 6.
* **Poster gap (%)**: the space between the posters, as a percent of the poster's short side. A fan has none. Default 1.

  The posters are the ones already in Jellyfin, in the item's own order, so no video is read. An episode in a playlist stands for its series, whose poster is shown once. In Edit Images each choice shows the next posters, or puts a different one first when they all fit. An item whose own items have no poster on the server uses a frame, and so does everything that is not a collection, folder, or playlist.
* **Fill strategy**: how the canvas fits the poster. Original, Fill, or Fit. Portrait and square images always crop to fit, since neither cut of a widescreen frame can keep its original shape. Default Original.
* **Landscape aspect ratio**: output aspect ratio for landscape images. Default 16:9.
* **Portrait aspect ratio**: output aspect ratio for portrait images. Default 2:3. Square images are always 1:1 and have no ratio to set.
* **Safe area**: margin kept clear around all edges. The percent applies to the poster's short side and the same pixel amount is used on all four sides. Default 5.
* **Element spacing**: gap kept between stacked elements such as the logo, title, and subtitle, as a percent of the poster's short side. Every style resolves its spacing through this one value, so raising it pushes elements further apart everywhere. Default 2.

## Overlay

Most designs wash the overlay across the whole frame, so the gradient and its second color mean what they say. Three shape the overlay themselves and name these settings for what they draw.

* **Palette colors**: replace the overlay colors with the dominant color sampled from each image. The secondary becomes a darker shade of it. While it is on, **Overlay color** reads **Overlay opacity** and **Secondary overlay color** reads **Secondary overlay opacity**, each a slider in percent, since the image gives the color and only the opacity still applies. Default off.
* **Overlay color**: the color drawn over the canvas. Bloom calls it **Bloom color**, Striped calls it **Band color**, and Fade calls it **Fade color**. Default #66000000.
* **Overlay gradient**: the direction the overlay blends in. None, Left to right, Bottom to top, Top left corner to bottom right corner, or Top right corner to bottom left corner. Bloom, Striped, and Fade do not offer it, since each builds its own overlay and has nothing for a direction to act on. Default None.
* **Secondary overlay color**: the gradient's far end, shown once a gradient is chosen. Bloom draws it as the **Rim color** the bloom fades out to and Striped as the **Pinstripe color** on its sash, so both show it always. Fade draws from one color alone and does not offer it. Default #66000000.

## Logo

![Logo](screenshots/Designs-Logo.png)

Every design can show the item's logo. The logo is the one selected for the item, then its season, then its series. It sits in the largest space the text leaves clear for its shape, so it never runs into the title or subtitle, and the static graphic steps around it. That space can be beside the text as well as above or below it, such as next to Fade's sideways title. It also keeps off Striped's sash and Split's poster panel. Cutout's cut letters are the image itself, so a logo there sits over them.

* **Show the logo**: draw the logo on this design. Default off.
* **Logo position**: vertical placement in the space the text leaves. Top, Center, or Bottom. Default Center.
* **Logo alignment**: horizontal placement. Left, Center, or Right. Default Center.
* **Logo height**: the tallest the logo is drawn, as a percent of the poster's short side. A wide logo is drawn shorter so it fits the width. Default 30.
* **When there is no logo**: Nothing leaves the space empty. Text draws the item's name as a text logo, with all the style of a logo design. Default Text.
* **Text logo design**: the logo design from the [Logos](#logos) tool that draws the name, shown when the fallback is Text. Its font, colors, fill, outline, effect, warp, spacing, and small linking words all apply, laid out in the room the logo has. A frame fill takes its picture from the poster's own image. A removed logo design uses the first one. Default the first logo design.
* **Behind the logo**: Nothing, Drop shadow, or Bloom, to help the logo stand out from a busy picture. Drop shadow casts a soft shadow of the logo's own shape, down and to the right. Bloom is a soft pool of color just larger than the logo. The graphic keeps clear of either. Default Nothing.
* **Shadow or bloom color**: ARGB hex color for the shadow or bloom, shown when there is one. Its alpha sets how strong it is. Default black at 70%.

## Static Graphic

* **Graphic file path**: path to an image drawn above the canvas and below the text. It steps aside from the text and the logo.
* **Graphic position**: vertical placement. Top, Center, or Bottom. Default Center.
* **Graphic alignment**: horizontal placement. Left, Center, or Right. Default Center.
* **Graphic size (%)**: size of the graphic as a percent of the poster's short side. The graphic keeps its own proportions inside that size, so it is never stretched. Default 25.
* **Behind the graphic**: Nothing, Drop shadow, or Bloom, drawn the same way as behind the logo. Default Nothing.
* **Shadow or bloom color**: ARGB hex color for the graphic's shadow or bloom, shown when there is one. Default black at 70%.

## Title

* **Show title**: draw the title, which is the item's own name. That is the episode name for an episode, a named season's name for a season, and the series or film name otherwise. Default on.
* **Long titles**: what to do when a title does not fit. Ellipsis trims it. Abbreviate shortens it in stages. It tries the text before a divider, then the first sentence, then the first letter of every word with periods such as L.O.T.R., keeping dividers and skipping middle initials if still too wide. Drop name hides it. Default Ellipsis.
* **Use custom font**: use a font file instead of a family. Default off.
* **Font path**: path to the custom font file.
* **Font**: font family for the title, from the uploaded, bundled, and installed fonts in [Fonts](#fonts). Default Montserrat, a bundled font.
* **Font style**: Normal, Bold, Italic, or Bold italic. Default Bold.
* **Font size**: text size as a percent of the poster's short side. Default 10.
* **Font color**: the title's color. Default #FFFFFFFF.
* **Letters filled with**: Color, Gradient, or Metallic. Gradient blends from the font color at the top to **Gradient end color** at the bottom. Metallic is a polished sheen in the font color, chrome for white and gold for a yellow. Default Color.
* **Gradient end color**: the gradient's bottom color, shown when the fill is Gradient. Default #FF8FA3B8.
* **Outline**, **Outline color**, and **Outline width (%)**: an optional stroke around the title, its width a percent of the font size. Default off, black, 4.
* **Effect**: an effect drawn with the title. None, Hard shadow, Long shadow, Extrude, Glow, or Neon. Hard shadow is a crisp copy offset down and right, Long shadow trails far down and right, and Extrude stacks a solid block of depth under the letters. Glow is a halo in the font color, and Neon draws the letters as glowing tubes of it. A glow and neon replace the soft shadow the design draws under text. Default None.
* **Effect color**: the color of a hard shadow, long shadow, or extrude, shown for those three. Its opacity applies to the whole effect. Default #FF000000.

## Subtitle

* **Show subtitle**: draw the subtitle, the smaller line beside the title. An episode shows its season and episode, a season shows which season it is, and the three settings below pick what everything else shows. Default on.
* **Movie subtitle**: what a movie or other video shows. Year, Runtime such as 2h 5m, Genre, or None. Default Year.
* **Series subtitle**: what a series shows. None, Year, Years such as 2008–2013, Number of seasons, or Genre. A series still running shows its first year and a dash, such as 2019–, and specials are not counted. Default None.
* **Collection subtitle**: what a collection, folder, or playlist shows. None, Number of items such as 12 MOVIES, Years its items span, or Genre. Genre is its own first genre, or the one most of its items share. Default None.

  Words are in the language of the item's metadata, and a fact Jellyfin does not have leaves the subtitle out. Cutout, Numeral, Timeline, and Fade have no line for these, since each draws a number or the name itself.
* **Hide a repeated subtitle**: drop the subtitle when it adds nothing the title has not already said. A season named "Staffel 12" or "Series 12" sits beside a "SEASON 12" label, which is one piece of information written twice. A season with a name of its own, such as "The Glump Saga", keeps both lines, and so does one named "12 Monkeys". A season named plainly "Season 12" never had a second line to drop, since its label is promoted into the title already. Default off.
* **Long subtitles**: what to do when the subtitle does not fit the width it has, which happens on a narrow portrait poster. Short code says the same thing as S12E07, Shrink to fit keeps the words and sets them smaller, and Ellipsis trims them. Whatever is chosen, the line is squeezed as a last resort rather than allowed over the edge. Default Short code.
* **Use custom font**: use a font file instead of a family. Default off.
* **Font path**: path to the custom font file.
* **Font**: font family for the subtitle, from the uploaded, bundled, and installed fonts in [Fonts](#fonts). Default Montserrat, a bundled font.
* **Font style**: Normal, Bold, Italic, or Bold italic. Default Bold.
* **Font size**: subtitle size as a percent of the poster's short side. Default 7.
* **Font color**: the subtitle's color. Default #FFFFFFFF.
* **Letters filled with**: Color, Gradient, or Metallic. Gradient blends from the font color at the top to **Gradient end color** at the bottom. Metallic is a polished sheen in the font color, chrome for white and gold for a yellow. Default Color.
* **Gradient end color**: the gradient's bottom color, shown when the fill is Gradient. Default #FF8FA3B8.
* **Outline**, **Outline color**, and **Outline width (%)**: an optional stroke around the subtitle, its width a percent of the font size. Default off, black, 4.
* **Effect**: an effect drawn with the subtitle. None, Hard shadow, Long shadow, Extrude, Glow, or Neon. Hard shadow is a crisp copy offset down and right, Long shadow trails far down and right, and Extrude stacks a solid block of depth under the letters. Glow is a halo in the font color, and Neon draws the letters as glowing tubes of it. A glow and neon replace the soft shadow the design draws under text. On Cutout the subtitle is the letters cut out of the overlay, so the effect is drawn into the overlay around each hole, and **Letters filled with** and the subtitle's own outline are not offered. Default None.
* **Effect color**: the color of a hard shadow, long shadow, or extrude, shown for those three. On Cutout it colors every effect, since the cut letters have no color of their own. Its opacity applies to the whole effect. Default #FF000000.

## Logos

The Logos tool, previewing a sample name.

![Logos](screenshots/Logos.png)

Logo designs are stored in their own file, `logos.json`, in the `bract` folder under Jellyfin's data path, rather than inside the plugin configuration. Editing a logo therefore never rewrites the rest of your settings.

* **Logo Design**: the list at the top picks the logo design being viewed and edited, with **New**, **Rename**, and **Remove**. At least one must exist. Removing one sends its logos to the first logo design, and drops it wherever it was a second or third design.
* **Live preview**: the logo drawn over a **Dark**, **Light**, or **Checkered** background. Select it to enlarge it. When the color is sampled from the item's artwork, the poster or backdrop it is sampled from shows under it.
* **Sample name**: the name the preview draws. It is never saved. Left empty, the preview draws the sample series name.

### Text

* **Logo source**: Title, Original title, Sort title, or Folder name. Falls back to the title when the chosen name is empty. Default Title.
* **Letter case**: how the letters are cased, whatever case the name arrives in. As written, Uppercase, Lowercase, or Title case. Default As written.
* **Remove year**: remove a year in brackets such as (2019). Folder names also lose a trailing year and tags like [tvdbid-12345]. Default on.
* **Names with a subtitle**: how to treat a name split by a colon or spaced dash. Draw the whole name, Title only, Subtitle only, Title large, subtitle small below, or Subtitle large, title small above. The two size layouts read the way a spin-off's own logo usually looks. A name with no colon or dash is always drawn whole. Default Draw the whole name.
* **Small line size (%)**: the small line's size as a percent of the large one, in the two size layouts. Default 45.
* **Remove pattern**: an optional regular expression whose matches are removed. An invalid pattern is ignored.
* **Line limit**: the most lines a name may wrap onto, 1 to 4. An extra line is only used when it lets the lettering grow noticeably, so a short name stays on one line. Default 2.

### Font

* **Use custom font**: use a font file instead of a family. Default off.
* **Font path**: path to the custom font file.
* **Font**: the typeface, from the uploaded, bundled, and installed fonts in [Fonts](#fonts). Default Montserrat, a bundled font.
* **Font style**: Normal, Bold, Italic, or Bold italic. Default Bold.

### Color

* **Letters filled with**: Color, Frame from the show, Gradient, or Metallic. A frame fill cuts the letters out of a picture, taken from the same shared set of frames the show's other images come from, and brightened so it still reads on a dark background. A heavy font shows more of the picture and an outline helps it stand out. With a frame fill, the Edit Images dialog offers several logos, each cut from a different frame. Gradient blends from the text color at the top to **Gradient end color** at the bottom. Metallic is a polished sheen in the text color, chrome for white and gold for a yellow. Default Color.
* **Color from**: Chosen color, the main color of the item's own Top level poster or Top level backdrop, lifted to stay legible, or Picked by name. Picked by name gives each show one of ten palettes, chosen from its name, so the same show always gets the same colors and a library of shows gets a mix. Default Chosen color.
* **Text color**: the letters' color. With **Color from** set to Top level poster, Top level backdrop, or Picked by name, it reads **Text opacity**, a slider in percent. The sampled or picked color is then drawn at that opacity, and the chosen color is used only when the artwork cannot be read. Default #FFFFFFFF.
* **Gradient end color**: the gradient's bottom color, shown when the fill is Gradient. With **Color from** set to Picked by name it reads **Opacity**, since the palette gives the color. Default #FF8FA3B8.
* **Drop Shadow**: a soft shadow under the letters. Default off.
* **Outline**, **Outline color**, and **Outline width (%)**: an optional stroke around the letters, its width a percent of the font size. Default off, black, 4.

### Style

**Style** bends and dresses the lettering. A logo with any of it is fitted to the room again after it is shaped, so a bent or spaced out name still fills the logo. With a warp, letter spacing, or small linking words, a name that takes two lines is broken where its lines come out most even, and never inside a run of linking words such as of the.

* **Warp**: bends the lettering. None, Arch, Valley, Bulge, Wave, Rise, or Picked by name. Arch lifts the middle of the name and Valley drops it. Bulge makes the middle letters taller, Wave rises and falls once across the name, and Rise grows the letters from left to right. Picked by name gives each show one of the others, chosen from its name. Default None.
* **Warp strength (%)**: how far the lettering bends, shown when a warp is chosen. Default 25.
* **Letter spacing (%)**: space added between letters, as a percent of the font size. Below 0 sets them closer. Default 0.
* **Small linking words**: sets words such as of, the, and, in, and & at half size, lifted to sit on the middle of the large letters, and lifts a leading The onto a small line above the name. The first and last words always stay full size. With **Letter case** set to Title case, linking words after the first stay lowercase, as in Kings of the Desert. Default off.
* **Effect**: an effect drawn with the letters. None, Hard shadow, Long shadow, Extrude, Glow, or Neon. Hard shadow is a crisp copy offset down and right, Long shadow trails far down and right, and Extrude stacks a solid block of depth under the letters, outlined too when the letters are. Glow is a halo in the text color, and Neon draws the letters as glowing tubes of it. A glow and neon draw no drop shadow. Default None.
* **Effect color**: the color of a hard shadow, long shadow, or extrude, shown for those three. Its opacity applies to the whole effect. Default #FF000000.

### Size

* **Width** and **Height**: the room the lettering is laid out in, not the size of the file. The finished logo is trimmed to its own artwork, the way a downloaded clear logo is, so the PNG is usually smaller than this. Default 800 by 310, the common HD clear logo proportions.
