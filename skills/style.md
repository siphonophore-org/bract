# Style

How every page, dialog, sidecar, label, and message in this plugin looks and reads. It is drawn from Stolon and from every Siphonophore plugin, so the same rules carry to each of them.

Stolon is [Siphonophore.Stolon](https://github.com/siphonophore-org/stolon). Its README documents each component's options. This guide says which component to use, when, and what to write in it.

## Principles

1. **One component per concept.** When Stolon has it, use it. Look before you build, per [Find the Component](#find-the-component). When Stolon lacks it and a second plugin needs it, add it to Stolon. Never build a second version.
2. **Short beats complete.** A label is a few words. A description is one sentence. A message is one sentence.
3. **The page explains itself.** A reader understands a setting from its label and its one line description, without the docs.
4. **The same thing has the same name everywhere.** The label, the docs, the message, and the activity log use one word for one concept.
5. **Follow Jellyfin.** Use Jellyfin's own markup and theme, so the plugin looks like part of the dashboard.

## Writing

### The Rules

These rules apply to every string a user can see. That includes HTML, JS, C# messages the API returns, and activity log entries.

* **No em dashes or en dashes as punctuation.** Split the sentence, or join it with a comma and "and". An en dash in a numeric range, such as `22–6`, is fine.
* **No semicolons.** Split the sentence.
* **Avoid colons.** Never end a label with one. In a sentence, rewrite it. "How fast files move: downloads and uploads." becomes "Sets how fast files move in each direction."
* **One sentence.** Two only when the second gives the fix or the consequence.
* **End every sentence with a period.** Labels, buttons, titles, tool names, tabs, and table cells are not sentences and take no period.
* **No "please", "successfully", "simply", or "just".**
* **No exclamation marks.**
* **No ALL CAPS for emphasis.** Say why it matters instead.
* **No "(s)".** Write the right plural for the count.
* **No contractions.** Write "cannot", not "can't".
* **No "e.g." or "i.e.".** Write "such as".
* **American spelling.** Color, behavior, favorite, center.
* **Use the reader's words.** "Design" and "film", not "poster configuration" and "movie item", unless the text is for developers.

### Casing

Every string a person reads is in sentence case, mirroring Jellyfin, such as "Allow media playback". Only the first word, proper nouns, and the words in `Localization/casing.json` start with a capital.

| Text | Example |
| :--- | :--- |
| Tool name | Designs |
| Tab inside a tool | Primary |
| Section and collapsible title | Frame extraction |
| Field label | Samples per frame |
| Checkbox label | Detect letterboxing |
| Button, verb first | Edit series |
| Dialog title | Remove design |
| Column header | Primary |
| Description, message, placeholder sentence | Crops black bars off an extracted frame. |

* Write the words in `Localization/casing.json` exactly as listed, such as "Edit Images" and "ARGB". Add a product name, format, or acronym there when the plugin starts to use it. See [translations.md](translations.md#casing).
* A Jellyfin string keeps Jellyfin's wording.
* Docs headings are Title Case, per [documentation.md](documentation.md#headings). Labels quoted in the docs keep the page's case.

### Words to Use

Pick the word on the left every time.

| Use | Not | When |
| :--- | :--- | :--- |
| Remove | Delete | Takes an entry out of a list or the config, and nothing on disk is lost |
| Delete | Remove | Destroys data, files, or history that cannot come back |
| Clear | Empty, Reset | Removes every entry in a list or log |
| Reset | Restore | Puts settings back to their defaults |
| Save | Apply, Update | Writes changes to the config |
| Done | OK, Close | Closes an editor and keeps its changes |
| Cancel | Close, No | Closes without keeping changes |
| Add | New, Create | Puts a new entry into a list on the page |
| New | Add, Create | Starts a new record in a record picker |
| Import, Export | Load, Upload, Download | Reads a template from a file, or writes one |
| Select | Pick, Choose, Tick, Click | Any instruction to make a choice |
| Turn on, Turn off | Enable, Disable, Tick, Untick | An instruction about a checkbox or toggle |
| Leave blank | Leave empty | An empty field means the default |
| ARGB hex | Hex, color code | A color with its opacity first, such as #66000000 |
| Could not | Failed to, Unable to | An error message |

The control names its own result. "Remove" on a design takes it out of the config and leaves every image already made alone, so it is Remove. Nothing on these pages deletes a file.

### Labels

* Two to four words. Name the thing the field holds, not the action.
* Put a unit at the end in lowercase parentheses, such as **Edit Images cache (minutes)**. Use symbols for standard units, such as `%`, as in **Brighten frame (%)**.
* No colons, periods, or question marks.
* A checkbox label names the feature it turns on, never "Enable X". Write **Detect letterboxing**, not **Enable letterbox detection**. The one exception is the master switch at the top of a section, which reads **Enable** followed by the section name.

### Descriptions

A `fieldDescription` sits under every field that is not obvious from its label.

* One sentence that says what the setting does, starting with a verb. "Crops black bars off an extracted frame."
* Add a second sentence only for the default or a consequence. "0 uses every video."
* Describe the current behavior only. Never "now" or "no longer".
* Never repeat the label.
* Put units, ranges, and what blank means here, never in the label or the placeholder.

| Bad | Good |
| :--- | :--- |
| How frames are chosen: score several, keep the best. | Scores several frames for each one kept. |
| Empty picks new frames; a number repeats them. | Makes frame choice repeat. Leave blank for new frames each refresh. |
| This setting enables the detection of letterbox bars on frames. | Crops black bars off an extracted frame. |

A section intro is one `fieldDescription` right under the section title. It says what the section is for in one sentence.

### Placeholders

A placeholder shows an example of a valid value. It is never the only place an instruction lives, since it disappears once the reader types.

* Show a realistic example with no prefix. `#66000000`, not `e.g. #66000000`.
* Use generic names only, such as `Anime` for a profile or `Bold Titles` for a design.
* For an override that falls back to a default, show the value it falls back to. When that value is not known, write `Default`.
* For a search box, write "Search" and the noun, with no ellipsis. `Search items`.
* For a secret already stored, Stolon's `bindSecretField` writes "Saved, leave blank to keep". Leave it as is.
* Never put a sentence in a placeholder. Move it to the description.

### Buttons

* A verb, or a verb and a noun. **Save**, **New**, **Edit series**.
* Name the object when the page has more than one of that action. **Edit series** and **Edit movies** sit on the same page.
* Every Save reads **Save**, with no noun, even when a page has several saves.
* An icon only button carries a `title` of one to three words, such as `Remove` or `Expand`. Never a sentence.
* A button that runs for a while shows progress in place. See [Progress](#progress).

### Messages

A message reports what happened in one sentence that ends with a period.

| Kind | Pattern | Example |
| :--- | :--- | :--- |
| Saved | `<Thing> saved.` or `Saved.` | Designs saved. |
| Done | `<Thing> <past verb>.` | Design exported. |
| Working | `<Verb>ing…` | Rendering… |
| Could not | `Could not <verb> the <thing>.` | Could not save the designs. |
| Could not, with a fix | Add one sentence with the fix | Could not load the designs. Reload the page. |
| Missing input | `Enter <the thing>.` or `Select <the thing>.` | Enter a name. |
| Nothing found | `No <things> found.` | No movies found. |

* Use the ellipsis character `…`, never three dots, and only for work in progress.
* When the server gave a reason, show it with `shared.errorText(err, 'Could not save the designs.')`, which resolves to the text.
* Name the count with a correct plural, with `plural` from Stolon.
* Never say "error occurred". Say what could not happen.

### Confirm Dialogs

A confirm asks one question and states the consequence.

```js
confirmDialog('Remove Bold? Its images in Anime use the default design.', {
    title: 'Remove design',
    confirmText: 'Remove',
    destructive: true
});
```

* The message is a question, then one sentence on the consequence. "Remove Anime? Its assigned items use the default profile."
* The title is the action in sentence case, such as **Remove design**. Never leave the default **Confirm**.
* The confirm button repeats the action verb, such as **Remove** or **Delete**. Never **OK** or **Yes**.
* Set `destructive: true` for anything that loses data.
* Never "Are you sure you want to". Ask the question directly.
* Never use `window.confirm` or `Dashboard.confirm`.

### Empty States

| Where | Pattern | Example |
| :--- | :--- | :--- |
| List in a form | `No <things> assigned.` | No movies assigned. |
| Filtered list | `No <things> match.` | No series match. |
| Nothing to pick from | `No <things> found.` and the fix | No movies found. Add movies to a library first. |

Use `shared.emptySection(text)` for a region and `shared.emptySection(text, { inline: true })` for a list.

### Messages From C#

The API returns text that the page shows as is, so it follows the same rules.

* A full sentence that starts with a capital and ends with a period. "The preview could not be drawn."
* Say what is wrong and, when it helps, what to do. "At least one logo design is required."
* Never return an exception message, a stack trace, or a type name.

## Color

### Tokens

Use Stolon tokens. They follow the dashboard's theme, light themes included. Never write a hex value for something these cover.

| Token | Use |
| :--- | :--- |
| `--stolon-accent` | Links, focus rings, primary buttons, progress |
| `--stolon-accent-hover` | Hover on accent elements |
| `--stolon-fg` | Washes on elements that fade their own text |
| `--stolon-surface` | Panel and dialog backgrounds |
| `--stolon-border` | Every border and divider |
| `--stolon-gap-wide` | Space between components, such as one field row and the next |
| `--stolon-gap-narrow` | Space inside a component, such as between a label and its field |
| `--stolon-mono` | Code, ids, paths, and raw errors |
| `--stolon-success`, `--stolon-warning`, `--stolon-error` | Solid status colors |
| `--stolon-<color>-bg`, `--stolon-<color>-fg` | Tinted badge and card backgrounds and text, for green, red, orange, purple, blue, and gray |

### Meaning

A color means the same thing on every page and in every plugin.

| Color | Means | States |
| :--- | :--- | :--- |
| Green | Done and healthy | Active, Synced, Downloaded, Succeeded |
| Red | Failed, or about to lose data | Error, Errored, Failed, Deleting, Pending deletion |
| Orange | Waiting, or needs attention soon | Queued, Expired, Warning |
| Purple | Working right now | Pending, Downloading, Locked, Pending download |
| Blue | Informational | Admin, Imported, Pending replacement |
| Gray | Off or not applicable | Disabled, Ignored, Skipped, Group |

* Map a status to a color through `BADGE_STATES`. Never keep a second map in the plugin.
* Disabled is gray when it means off. Red is only for failure.
* Use "orange" for the warning color in class names, never "amber", "yellow", or "warning".
* Never use color alone. A badge always has a word, and a dot always has a `title`.

## Page Structure

### Shell

Every tool's page uses Jellyfin's page shell. The tool app takes the page's view out of its markup and shows it beside the sidebar, and the shell's heading names it.

```html
<div data-role="page" class="page type-interior pluginConfigurationPage"
     data-require="emby-input,emby-button,emby-select,emby-checkbox"
     data-controller="__plugin/bract_settings.js">
    <div data-role="content">
        <div class="content-primary">
            <div class="verticalSection">
                <div class="fieldDescription">Sets how each poster design draws its image.</div>
            </div>
        </div>
    </div>
    <link rel="stylesheet" href="configurationpage?name=bract_stolon.css">
    <link rel="stylesheet" href="configurationpage?name=bract_shared.css">
</div>
```

* A tool opens with one intro line, a `fieldDescription` of one or two sentences. It has no `h1` and no title of its own, since the tool app draws the heading.
* List `data-require` in the order `emby-input,emby-button,emby-select,emby-checkbox`, dropping any the page does not use.
* Use no inline `style` attributes. Add a class to the plugin CSS, or to Stolon when it is reusable.

### Sidebar

* Bract is one menu page, `bract`, built by `createBractApp` with Stolon's tool app. Each sidebar entry is a tool, with its own registered page and script, wired with `createBractPage`, and swapped in place. A tool sets no Jellyfin tabs.
* The Dashboard is the first entry. Its cards sum up the libraries that draw with Bract, the designs, the logo designs, the profiles, and the fonts. A card with a tool behind it opens that tool with `openTool`.
* Entry names are one word, each with a Material icon. No two entries share an icon.
* Keep the list in one place, `bractTools` in `bract_shared.js`, never copied into each page.
* Order entries from what is used most to what is set once. Bract is **Dashboard**, **Designs**, **Logos**, **Profiles**, **Settings**.
* Say "tool" for a sidebar entry and "tab" only for a Sub Tab inside a tool, such as **Primary** under **Images**.

### Sections

| Need | Component |
| :--- | :--- |
| A page with several independent groups of settings | `stolon-collapsible-section`, one per group |
| A group that is always open | `stolon-collapsible-section stolon-fixed`, whose header is a `div.stolon-collapsible-header` with no arrow, so it matches the collapsible sections around it |
| A heading inside a section | `stolon-subsection-title` |
| Settings that only matter when a checkbox is on | `stolon-indent` under the checkbox, shown with `shared.bindReveal` |
| A setting that only matters for one choice of a dropdown | A plain `inputContainer` beside it, hidden with `shared.setVisible`. Never put `stolon-indent` on a field itself, such as an `inputContainer` or a `bract-field`, and never nest one indent in another |

* A collapsible header is a `button.stolon-collapsible-header` holding `stolon-collapsible-tile`, `stolon-collapsible-title`, and `stolon-collapsible-icon`. Stolon replaces the icon with `expand_more`.
* A closed section carries `stolon-collapsed` on its header and on its `stolon-collapsible-content`, and a hidden one carries `stolon-hidden`. Every Stolon modifier has the `stolon-` prefix.

Every section on every tool leads with an icon tile. The tile names the topic at a glance, and makes a long page easy to scan.

* A section header holds `<span class="stolon-collapsible-tile" aria-hidden="true"><span class="material-icons">…</span></span>` before its `stolon-collapsible-title`. A section built in script passes `icon` to `createCollapsibleSection`, which draws the same tile.
* A reset or action row holds the same tile before its `stolon-reset-info`.
* Pick the Material icon that names the topic, such as `movie_filter` for **Frame extraction** and `font_download` for **Fonts**.
* Give each section its own icon. Two sections on one tool never share one, and `bract_shared.test.mjs` checks it.
* The tile takes the accent color when its section has no on or off switch. A section that turns its feature on or off takes `stolon-green` while it is on and `stolon-gray` while it is off, and follows the switch as it changes.
* Never use a tile for decoration alone.
* A section opens with at most one help line, and a field has at most one description. Fold two into one of one or two sentences, and move detail to the docs.
* Start collapsibles closed, except the first one on a page someone opens to act on. **Settings** has **General** open, then **Frame extraction** and **Fonts** closed.
* Give every top level group on one page the same header. A preview, a chart, or a summary takes the `stolon-fixed` section, never a bare `stolon-subsection-title`.
* Hide a whole section while its feature is off or it has nothing to show. Never show an empty section.
* Put anything that depends on a picker under that picker, and redraw it when the pick changes.

### Saving

Pick one model per page and keep it.

| Model | Use it when | Save |
| :--- | :--- | :--- |
| One Save per page | Settings depend on each other | One Save Bar, the last thing on the page |
| One Save per section | Sections are independent and long | One Save Bar, the last thing in each section's content |
| Editor sidecar | Each record is edited on its own | **Save** in `openEditorSidecar` |

**Designs**, **Logos**, **Profiles**, and **Settings** each have one Save for the page. Every page and section Save is the same:

1. It is Stolon's `createSaveBar` with `fill: true`, drawn through `createBractSaveBar` in `bract_shared.js`. Its button reads **Save**, never **Save settings** or a noun.
2. The Save Bar is the last element of what it saves. Nothing sits beside it or below it, and no divider line sits above it. On **Settings** it is the last thing on the page, under **Fonts**.
3. Any other actions that belong with that Save, such as **Reset to defaults** or **Test**, go in one `<div class="stolon-button-row">` directly above it. Each is `raised stolon-button stolon-secondary stolon-fill`, or `stolon-destructive stolon-fill` for one that deletes or resets data. A select that belongs there stays a normal `emby-select` in the row. No `stolon-small` buttons in that row. Stolon spaces that row. Its buttons have no margin of their own, so their edges line up with the Save Bar's, the row sits one `--stolon-gap-narrow` above the Save Bar, and its buttons use the same font weight as Save. A plugin adds no margin, gap, or weight of its own. The Save Bar's element goes directly after the row, never inside a wrapper, since Stolon spaces them as siblings.
4. Never hand place a Save button, a small Save, a Save Bar without `fill`, or a status line or unsaved indicator of its own beside it. No plugin CSS positions a Save or its neighbours.

* **Fonts** in **Settings** is its own form, with a bar reading **Upload** as the last element of its section. It is the one bar that does not read **Save**, since it uploads files rather than saving settings.
* `createBractSaveBar` checks every shown field through `validateAll` first, opens the section that holds the first invalid field, wires `setDirty` from the change tracker, and its `onSave` returns the save promise. Its line reports unsaved changes and the result.
* `onSave` rejects with an Error or a sentence, and the Save Bar shows it.
* Track unsaved changes with `createChangeTracker`, and pass it to the Save Bar.
* Guard leaving the page with `page.guardUnsaved`.
* Save with a read, change, and write of the configuration, through `shared.getConfig` and `shared.saveConfig`, or `shared.saveConfigWith`.

## Components

Every component below is in Stolon. Use it as Stolon ships it. When it does not fit, change Stolon. A Stolon component used wrong is worse than none, so look at the result on a test server, not only in the code.

### Find the Component

Before writing markup for a list, a row editor, a chart, or a picker, look for it in Stolon.

```bash
grep -o "export function create[A-Za-z]*" ~/.nuget/packages/siphonophore.stolon/<version>/assets/stolon.d.ts
```

* The typings in that file document every option of every component. Read the component's block before using it.
* Rows of fields with Add and Remove are a `createRepeater`. A list of checkboxes is a `createCheckboxList`. A used amount out of a limit is a `createUsageMeter`. Parts of a whole are a `createPieChart`.
* A hand built version of any of these is a defect, even when it looks the same.
* When a Stolon component lacks one thing the page needs, use the component and report the gap to Stolon. Never fall back to building it by hand.
* Never put a stand in where a Stolon option exists, and never keep a Stolon gap quietly. Name the missing option under [Hand Built Pieces](#hand-built-pieces) and ask Stolon's owner for it.

### Fields

| Need | Use |
| :--- | :--- |
| Text, number, or URL | `inputContainer` with `<label for>`, `<input is="emby-input">`, and a `fieldDescription` |
| Choice from a short list | `selectContainer` with `label.selectLabel` and `<select is="emby-select">` |
| On or off | `checkboxContainer checkboxContainer-withDescription` with `emby-checkbox` and `fieldDescription checkboxFieldDescription` |
| A mode that needs a sentence per option | `createChoiceGroup` with `stolon-choice` cards |
| Several on or off options in a row | `stolon-toggle-group` with `stolon-toggle` pills |
| Many checkboxes | `stolon-check-grid` |
| Library items, such as those a profile is assigned | `createMediaPicker` |
| Many items from a long or searchable list | `createCheckboxList`, with `renderRow` giving each row a `label`, a `sublabel`, and an `image` loader |
| Rows of several fields that are added and removed | `createRepeater` |
| Pairs of a name and a value | `createKeyValueEditor` |
| A list of plain text values | `createStringList` or `createTagInput` |
| Typeahead with removable chips | `createChipSelect`, with `single: true` for one choice |
| One user | `createUserSelector` |
| Several users | `createUserMultiSelector` |
| Several fields side by side | `stolon-field-row` with `stolon-field` |
| A secret | `bindSecretField`, `readSecretField`, and `clearSecretField` |
| A template with `{name}` tokens | `placeholderHint` and `bindPlaceholders` |
| Code or JSON, read only | `stolon-code-block` |
| A color setting | `createColorPicker` with `format: 'argb'`, through `bindColorField` in `bract_shared.js`, in a `bract-field` with its `<label for>` and `fieldDescription` |
| A number on a range, such as an opacity | `createSliderField` |
| A code, path, or link to copy | `createCopyField` |

* Use `emby-select`, never `stolon-selector-dropdown`, for a field. `stolon-selector-dropdown` is only for the record picker.
* Every input has a `<label for>`.
* A slider sets one number on a range, a color picker sets a color, and a copy field shows a code, path, or link. Never build any of them by hand.
* Never mount a Stolon component that holds inputs inside `inputContainer`. Stolon keeps checkboxes and radios there at their own size, but the server still stretches every other input to full width. Mount it in a plain wrapper, such as `bract-field`, with its label and `fieldDescription`, unless the component's typings say otherwise.
* A color setting whose color comes from the image, under **Palette colors** or **Color from**, shows only its opacity. `bindColorField` hides the Color Picker and shows a `createSliderField` in percent in its place, and the label reads **Overlay opacity**, **Secondary overlay opacity**, or **Text opacity**.

### Buttons

| Need | Class |
| :--- | :--- |
| Primary action | `raised stolon-button stolon-primary` |
| Destructive action | `raised stolon-button stolon-destructive` |
| Secondary action | `raised stolon-button stolon-secondary` |
| Compact action in a section | add `stolon-small`, never for a Save or the actions row above it |
| Save | Stolon's Save Bar through `createBractSaveBar`, full width, reading **Save** |
| Actions that belong with a Save | `raised stolon-button stolon-secondary stolon-fill`, or `stolon-destructive stolon-fill`, in one `stolon-button-row` directly above the Save Bar |
| Icon and label in a toolbar | `raised stolon-button` holding a `material-icons` span and a label |
| Icon only in a row | `stolon-row-btn`, with `stolon-dirty` for unsaved and `stolon-success` after saving |

* Every button is `<button is="emby-button" type="button">`.
* Icons are `<span class="material-icons" aria-hidden="true">name</span>`.
* A sidecar's close button is a `stolon-row-btn stolon-dialog-close` holding the `close` icon, at the end of its header. Never "✕", `&times;`, or another glyph. A confirmation dialog has no close button.

| Action | Icon |
| :--- | :--- |
| Add | `add` |
| Edit | `edit` |
| Remove or delete | `delete` |
| Copy | `content_copy` |
| Move up and down | `keyboard_arrow_up`, `keyboard_arrow_down` |
| Drag | `drag_indicator` |
| Expand | `expand_more` |
| Retry | `refresh` |
| Open | `chevron_right` |
| Import and export | `upload`, `download` |
| Show | `visibility` |

### Records

| Need | Use |
| :--- | :--- |
| One record at a time from a list | `stolon-selector` with New, Rename, and Remove |
| Records in priority order | `createSortableCardList` |
| A plain list of records | `stolon-card-list` with `stolon-card-item-*` |
| Edit one record in a sidecar | `openEditorSidecar` |
| A large searchable list | `createPaginatedTable` |
| Edit table rows in place | `stolon-bulk-edit-bar` and `stolon-edit-row` |
| Uploaded files | `createRecordList`, as **Uploaded fonts** does, with `createFilePicker` for the files to add |
| A thumbnail in a table row | A column `image(item)` loader with `imageShape`, one shape for each column |
| A mark on a table row, such as picked | The table's `rowClass(item, index)` |

* A record picker's actions read **New**, **Rename**, **Remove**, then **Import** and **Export**, in that order. **New**, **Rename**, **Import**, and **Export** ask for the name in Stolon's prompt sidecar, through `promptName`, never in a dialog.
* Use `createPaginatedTable` for any list that can grow past one screen. Rows open with `actions.onRowClick`.
* Give any other list that can grow past one screen `height: 'fill'`, so it ends at the bottom of the window and scrolls inside.

### Status

| Need | Use |
| :--- | :--- |
| The state of one item | `shared.statusBadge(text, state)` |
| A label on an item | `shared.badge(color, label)` |
| Counts at the top of a page | `shared.renderCards` with `stolon-cards` |
| What a tool holds, on the Dashboard | `createStatusCardGrid`, one card per tool, with `onClick` opening it through `openTool` |
| Label and value pairs | `stolon-record-card` |
| A notice in the page | `stolon-info`, `stolon-success`, `stolon-warn`, `stolon-error`, `stolon-neutral` |
| Raw failure text | `stolon-error-message` |
| The result of an action | `shared.setStatus` |
| A row of reset actions | `stolon-reset-group` with `stolon-reset-row` |

* Never use `Dashboard.alert` for a result. It blocks the page. Use `setStatus`.
* A notice holds one sentence. Use a callout for something the reader must know before acting, not for a result.

### Charts

| Need | Use |
| :--- | :--- |
| Parts of a whole, such as files by Storage | `createPieChart`, with `donut` and the total in `centerText` |
| How much of a limit is used, such as a cache | `createUsageMeter`, with `bytes: true` for sizes |
| Values compared across names | `createBarChart` |
| A value over time | `createLineChart` or `createSparkline` |

* Pick the chart by the question it answers. A single used of total bar is a Usage Meter, never a Bar Chart.
* Name each slice with a glossary term in sentence case, such as **Cached links**.
* Take colors from Stolon's series colors. Set a color only when it carries a [meaning](#meaning).
* Give every chart a `label`, and an `emptyText` sentence for when it has nothing to draw.
* Scope a chart to what the page shows. A chart beside a server picker counts that server only.

### Progress

* A task started from a button shows progress in that button with `shared.pollTaskProgress`.
* Progress inside a row uses `stolon-progress` and `stolon-progress-bar`.
* Never block the page with `Dashboard.showLoadingMsg`.

### Dialogs and Sidecars

A dialog is for a confirmation, or for one image shown large. It has no close button. Everything else, inputs, an editor, and the details of a selected item, is a sidecar that slides in from the trailing edge.

| Need | Use |
| :--- | :--- |
| A yes or no question | `confirmDialog` |
| A yes or no question about one item | `confirmDialog` with a `context` from `createDialogItem` |
| One image shown large | `openDialog` holding a Preview Frame, through `openImageDialog` in `bract_shared.js` |
| A name, or a few values | `promptSidecar`, through `promptName` in `bract_shared.js` for a name |
| Inputs, an editor, or the details of a row | `openSidecar` or `openEditorSidecar` |
| A sidecar already in the page markup | `bindSidecar` |

* A sidecar keeps its header, the title and the close button, and its shelf of buttons pinned, and only its body scrolls. Its shelf reads, from left to right, the destructive action, then **Cancel** and the other actions, then the primary action.
* Build sidecars in JS with `promptSidecar` and `openSidecar`. Use `bindSidecar` only when the markup is large and static.
* A dialog or sidecar title is in sentence case and names what it does.

## Layout

* Use Stolon's breakpoints, 768 px for tablet and 600 px for phone. Dialogs and sidecars size themselves.
* Test every page at 375 px wide. Nothing scrolls sideways except a table.
* Look at every changed page on a test server before calling it done. Reload the page after installing a build, since the dashboard caches scripts.
* Spacing comes from `--stolon-gap-wide` and `--stolon-gap-narrow`. Never add margins between fields.
* Never set a width in pixels on a field. Let it fill its container.
* Keep rows visibly separate, and put what each control does next to it. A lone toggle word at the far edge of a row is a defect.

## Accessibility

* Every input has a label, and every icon only button has a `title` and an `aria-label`.
* Every icon span has `aria-hidden="true"`.
* Rows that open on click also open with Enter and Space. Stolon's table and card list do this already.
* Never rely on color alone.

## CSS in This Plugin

* Plugin classes use the `bract-` prefix in kebab case. `stolon-` is reserved for Stolon.
* Keep plugin CSS for layout that only this plugin has. A component another plugin could use goes to Stolon.
* Never override a `stolon-` class. Change Stolon instead.
* When Stolon has a defect that breaks a page, report it and add one marked stopgap rule under a comment that names the defect. Delete the rule in the commit that moves to the Stolon version with the fix.
* Size a column in `rem` or `fr`. An `em` width changes with the font size of each row, so a smaller heading row falls out of line with its columns.
* Never define a color token. Use Stolon's.
* Watch for collisions with Jellyfin's own CSS. Jellyfin's global `.card` rule gives paint containment to any element with a bare `card` class. A Stolon component that draws a fixed popup, such as a select list or a color picker, must not sit inside an element with `contain`, `transform`, or `filter`, or its popup lands off screen.

## Hand Built Pieces

Nothing in the Dashboard, Designs, Logos, Profiles, or Settings tools is built by hand. `bract_shared.css` holds only layout between Stolon components: the preview column, the two Preview Frames side by side, the space under a section note, and the `bract-field` wrapper around a color setting. Add nothing hand built. When Stolon lacks an option, report the gap and add a row here naming the Stolon option that is missing.

## Checklist

Run every new or changed string through this list.

* [ ] No em dashes, en dashes as punctuation, or semicolons.
* [ ] No colon at the end of a label, and none in a sentence unless it introduces a list.
* [ ] One sentence, or two when the second is the fix or the consequence.
* [ ] Sentences end with a period. Labels, buttons, and titles do not.
* [ ] Sentence case for every string, mirroring Jellyfin, with the words in `casing.json` as written.
* [ ] No "please", "successfully", exclamation marks, ALL CAPS, "(s)", or contractions.
* [ ] The word matches [Words to Use](#words-to-use).
* [ ] Stolon's typings were searched before any markup was built by hand.
* [ ] The component comes from Stolon, unchanged.
* [ ] Each section leads with its own icon tile, and no two on one tool share an icon.
* [ ] Colors come from Stolon tokens and mean what [Meaning](#meaning) says.
* [ ] The docs use the same label.
