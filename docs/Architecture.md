# Poster Architecture

Bract uses a four layer rendering pipeline to create consistent posters across all styles.

## Layer 1: Canvas (Base Layer)

The foundation layer that provides the visual background for the poster.

**Options:**

- **Extract frame from video**: Extracts a frame from the video file using configurable extraction windows. A field of candidates is sampled at widely spaced points across the window and every one is scored before any is chosen, so the frame used is the best of the set rather than the first that was good enough. The sampling starts from a different point on each run, so refreshing offers a different frame rather than the same one.
- **Frame Scoring**: Each candidate is measured with its letterbox bars removed, since bars are not picture and scoring them drags every measurement toward black. Five things are weighed: tone, which favors a mid exposed frame and marks down the blown out as well as the crushed, fine detail, tonal range, colorfulness, which separates a striking frame from a flat gray one, and headroom, which prefers a frame with a calm band for the title to sit in.
- **Grid of extracted frames**: Tiles several extracted frames into one canvas, with a configurable number of frames and gap between them.
- **Posters of its items**: Lays out the posters of the items a collection, folder, or playlist holds as a wall, a fan, or a row. It reads the images already in Jellyfin, so no video is decoded. Anything else, or a group with no posters, uses an extracted frame.
- **Use series backdrop**: Uses the series' own backdrop image as the poster background, falling back to a transparent canvas when the series has none.
- **No background**: Creates a transparent canvas, so only the overlay, graphic, and text are drawn.

**Processing:**

- Optional brightening of the extracted frame, set by **Brighten frame (%)**
- Frames keep out of intros, credits, recaps, previews, and commercials where the server holds media segments for the item, with each kind optional
- Letterbox and pillarbox detection and cropping
- Aspect ratio adjustments and fill strategies

## Layer 2: Overlay (Color Tinting)

A translucent color layer applied over the canvas to enhance text readability and create visual cohesion.

**Features:**

- Configurable ARGB hex colors, whose first pair is the opacity
- Applied uniformly across the entire poster surface or use two colors blurred together
- Optional **Palette colors**, which sample the overlay color from the dominant color of each frame and keep only the configured opacity

## Layer 3: Graphics (Logo and Static Images)

The item's logo when the design shows it, then an optional static graphic, both above the canvas and below the text.

**Capabilities:**

- The logo selected for the item, its season, or its series, placed in the largest space the text leaves clear for its shape, or the item's name drawn with a logo design when there is none
- A static graphic that steps aside from the text and the logo
- A drop shadow of its own shape or a soft bloom just larger than it behind either one, when the design asks for it, with the reach of either kept clear by the layers after it
- User configurable file path for custom graphics
- Automatic sizing and positioning within safe area boundaries
- Supports PNG, JPG, and WEBP formats
- Maintains aspect ratio while fitting within poster constraints

## Layer 4: Typography (Text)

The top layer containing the title, the subtitle, and every other text element.

**Elements:**

- The subtitle, which is an episode's season and episode numbers, a season's label, or the fact the design picks for a film, a series, or a group, such as its year
- The title, drawn in an uploaded, bundled, or installed font, with automatic wrapping and configurable handling for names too long to fit
- Style specific typography, such as Roman numerals and cutout text
- Drop shadows and contrasting outlines for enhanced readability, and word art on every line: gradient and metallic fills, outlines, and shadow, extrude, glow, and neon effects
- A **Text position** setting that moves the title and subtitle to the top, center, or bottom on every style whose text is a block laid over the image

## Rendering Pipeline

Each poster style follows this exact four layer sequence. The modular approach allows for easy customization and additional poster styles.

Elements that stack vertically, such as the logo, title, and subtitle, are measured before any of them are placed, so they keep a consistent gap and cannot overlap. That gap is the **Element spacing** setting, applied the same way by every style.
