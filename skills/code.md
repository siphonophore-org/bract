# Code

How to write, comment, and test code in this plugin. It covers C#, JavaScript, HTML, CSS, Python, shell, and YAML.

## Stolon First

[Siphonophore.Stolon](https://github.com/siphonophore-org/stolon) holds everything two plugins could share. Its README lists every component and helper. Read it before you write anything new.

### Use What Stolon Has

* Use the Stolon type or component when one fits. Never write a local version, a wrapper that renames it, or a CSS override of a `stolon-` class.
* When Stolon almost fits, change Stolon. Never patch around it locally.
* Delete a local copy as soon as Stolon offers the same thing. Do it in the commit that moves to that Stolon version.
* Never shadow a Stolon name. A local `FormatUtilities` beside Stolon's `FormatUtilities` is ambiguous.
* Read Stolon from the package this plugin builds against. The package comes from GitHub Packages, through `nuget.config`. The C# source is in `~/.nuget/packages/siphonophore.stolon/<version>/src/`, and the JS typings are in `assets/stolon.d.ts` beside it.
* Treat the local Stolon checkout as read only. Stolon has its own owner and its own release, so report a gap and wait for the version that closes it.
* Moving a page's UI to Stolon components is UI work, even on a sensitive tool. Only stored data, routes, authentication, and secret handling are [stop and ask](../starthere.md#stop-and-ask) items.
* When Stolon differs from the local code it replaces, keep the local behavior in a small step around the Stolon call, and cover it with a test. `LogoDesignStore` counts an empty file as a first run on top of `JsonFileStore.TryLoad`, which tells a damaged file apart from a missing one.

| Need | Use from Stolon |
| :--- | :--- |
| Plugin class and config lock | `PluginBase<TPlugin, TConfiguration>` and `MutateConfiguration` |
| Serving Stolon's bundle with the pages | `GetSharedPages("bract")`, which serves `bract_stolon.js` and `bract_stolon.css` |
| JSON state file, such as `logos.json` | `JsonFileStore<T>` |
| Writing a file whole or not at all | `AtomicFile` |
| Paths inside a folder | `PathContainment` and `FileNameSanitizer` |
| Retry and backoff | `RetryPolicy`, `BackoffPolicy` |
| Parallel work | `ConcurrentTaskRunner` |
| Remembered answers with a limit and a lifetime | `ExpiringMap` |
| Hashes and sizes | `HashUtilities`, `ByteSize` |
| The clock | `TimeProvider`, and `UtcTime` for stored times |
| Formatting and names | `FormatUtilities`, `ItemTitles`, `FileNameSanitizer` |
| The one menu page and its sidebar | `createToolApp`, through `createBractApp` and `bractTools` in `bract_shared.js` |
| A tool's page lifecycle | `createConfigPage`, through `createBractPage` in `bract_shared.js` |
| Opening one tool from another | `openTool` |
| Status cards on the Dashboard | `createStatusCardGrid` |
| Page helpers | `createShared`, the `shared` bag on the page handle |
| Unsaved changes | `shared.createChangeTracker` and `page.guardUnsaved` |
| Saving and field checks | `createSaveBar` and `validateAll`, through `createBractSaveBar` in `bract_shared.js` |
| Showing and hiding fields | `shared.bindReveal` for a checkbox, `shared.setVisible` for any other rule, and `disableHiddenFields` in `bract_shared.js` so validation skips them |
| A name or a few other values | `promptSidecar`, through `promptName` in `bract_shared.js` |
| Generated images beside their fields | `createPreviewFrame` |
| Picking library items | `createMediaPicker` |
| Media items in a list | `createMediaCard` in a `createList` |
| A grid of choices by kind of item | `createMatrixGrid`, one per `createSubTabs` tab, with a cell that does not apply yet `disabled` |
| Uploaded files, and the files to upload | `createRecordList` and `createFilePicker` |
| Dialogs and sidecars | `confirmDialog` and `openDialog` for a confirmation or one image, `promptSidecar`, `openSidecar`, and `openEditorSidecar` for inputs and editors |
| Lists and row editors | `createRepeater`, `createSortableCardList` |
| Tables | `createPaginatedTable`, `createMatrixGrid` |
| Color fields | `createColorPicker` with `format: 'argb'`, and `createSliderField` for an opacity alone, through `bindColorField` in `bract_shared.js` |

### Move Code Into Stolon

Code belongs in Stolon when another plugin could use it unchanged. A helper with no Bract types in its signature is a candidate.

1. Add it to `../stolon/src/`, one file per component, following Stolon's [code guide](https://github.com/siphonophore-org/stolon/blob/main/skills/code.md).
2. Add tests in `Siphonophore.Stolon.Tests/`, and JS tests in `Siphonophore.Stolon.Tests/js/`.
3. Document it in Stolon's docs site inventory.
4. Pack it locally with `scripts/pack.sh` and build this plugin against it with `-p:RestoreAdditionalProjectSources=<stolon>/nupkg`.
5. Commit and push to Stolon, then run Stolon's **Release** workflow.
6. Raise the `Siphonophore.Stolon` version in this plugin's csproj, delete the local copy, and add a `developer` changelog line naming the Stolon version.

Never commit this plugin against an unreleased Stolon package.

## Comments

### The Rules

* Every class, method, function, and component gets a header comment.
* The header is the name, then a summary of one or two sentences, leaning to one.
* List inputs and outputs when there are any. One line each, as `name [type]: What or why`.
* Write no inline comments, with one exception. A branch whose reason is not obvious gets one short line above it.
* A branch comment says why, not what. Keep it under 15 words.
* Never comment what the code already says. `// Check if values differ` is noise.
* Never leave commented out code, TODO, FIXME, or HACK. Open an issue instead.
* Never describe history. "Used to", "now", and "was changed to" belong in commit messages.
* Use no em dashes or semicolons in comments.

```text
<Name>
<What it does, in one sentence.>

Inputs
name [type]: What it is or why it is needed.

Output
[type]: What comes back.
```

Leave out **Inputs** when there are none, and **Output** when nothing comes back.

### C#

C# uses XML docs so the compiler and IntelliSense read them. The member name is the title. The type comes from the signature, so a `param` gives only the what or why.

```csharp
/// <summary>
/// Reads the stored logo designs.
/// </summary>
/// <param name="logos">The stored designs, or empty when there are none or the file cannot be read.</param>
/// <returns><c>false</c> when the file exists but cannot be read, so a damaged file is left alone.</returns>
public bool TryLoad(out IReadOnlyList<LogoConfiguration> logos)
{
    logos = Array.Empty<LogoConfiguration>();
    if (_path == null)
    {
        logos = _memory.ToList();
        return true;
    }

    // A missing file is a first run, which may be seeded with a fresh design.
    if (!File.Exists(_path))
    {
        return true;
    }

    ...
}
```

* Every type and every member that is not private gets `<summary>`, every `<param>`, and `<returns>` when it returns a value.
* Private members get a `<summary>` when the name does not say enough.
* Use `<inheritdoc/>` on an interface or override member.
* Write `true` and `false` as `<c>true</c>` and `<c>false</c>`.
* A constructor summary is "Initializes a new instance of the <see cref="Name"/> class."
* Skip tautologies. `<param name="item">The item.</param>` says nothing, so write what the item is for.
* Put one type in each file, named after the type. A small enum used by one class may share its file.
* Match the namespace to the folder.

### JavaScript

```js
// createBractPage
// Wires a tool's page through Stolon's createConfigPage with this plugin's id and route prefix, and translates the page's marked markup before it binds.
//
// Inputs
// view [HTMLElement]: The tool's view, which the tool app passes to the controller.
// opts [object]: The bind, load, and onHide callbacks createConfigPage takes.
//
// Output
// [object]: The page handle from createConfigPage.
export function createBractPage(view, opts) {
```

* Comment every top level function, every function assigned to `shared`, and every exported function.
* Do not comment the methods inside a returned handle. List them in the Output line instead.
* Open each file with a header naming the file and saying what it holds in one sentence. Use no `// ====` banners.
* Only `bract_shared.js` imports Stolon, by the relative path `./configurationpage?name=bract_stolon.js`. It exports each Stolon builder a page uses, and every page imports from `./configurationpage?name=bract_shared.js`.
* A new tool is a page and a script in `Web/`, which the csproj embeds by a wildcard, a name in `Plugin.GetPages`, an entry in `bractTools`, and two files `build.sh` checks for.

### HTML

```html
<!-- Frame extraction -->
<!-- How frames are taken from a video and cleaned up. -->
<div class="verticalSection">
```

* One comment line naming each section or dialog where it starts, and an optional second line saying what it is for.
* Use no inline `style` attributes.

### CSS

```css
/* bract-preview-pair */
/* The landscape, portrait, and square Preview Frames side by side, each sized to its shape. */
/* Example: <div class="bract-preview-pair"><div class="bract-preview-shape"></div></div> */
.bract-preview-pair { ... }
```

* Three lines above each component, the name, what it looks like, and one example.
* Prefix every class with `bract-` in kebab case. `stolon-` is reserved for Stolon.
* Use Stolon tokens such as `--stolon-border` and `--stolon-fg` for colors. Never write a hex value for something Stolon already colors.

### Python, Shell, and YAML

* A Python module opens with a docstring that names it and lists its commands. Each function gets a one line docstring.
* A shell script opens with a comment saying what it does and how to run it.
* A YAML file opens with a comment saying what it is for. Comment a step only when its reason is not obvious.

## Layout

The plugin project, `Jellyfin.Plugin.Bract/`, keeps one kind of file in each folder. The namespace matches the folder.

| Path | Holds | Namespace |
| :--- | :--- | :--- |
| `Plugin.cs` | The plugin class, which builds the services and lists the pages. | root |
| `Api/` | `ConfigurationController` and the request bodies only it reads. | `.Api` |
| `Configuration/` | `PluginConfiguration` only. No web files. | `.Configuration` |
| `Web/` | The Bract page, `bract.html` and `bract.js`, each tool as `bract_<tool>.html` and `bract_<tool>.js`, and `bract_shared.js` and `bract_shared.css`. Each is an embedded resource. | none |
| `Localization/` | `en-us.json`, the plugin's own strings, and `casing.json`. Jellyfin's strings are `JellyfinString` items in the csproj. See [translations.md](translations.md). | none |
| `Assets/` | `Logo.png`, the demo images in `Assets/Demo/`, and the bundled fonts in `Assets/Fonts/<Family>/`. | none |
| `Models/` | Data classes, records, and enums, grouped in `Artwork/`, `Metadata/`, and `Poster/`. | `.Models` |
| `Services/` | The work, grouped in `Artwork/`, `Fonts/`, and `Posters/`, with one generator for each poster style in `Posters/Types/`. | `.Services` |
| `Providers/` | The Jellyfin image providers. | `.Providers` |
| `Utilities/` | Static helpers for drawing, text, color, and layout. | `.Utilities` |

Outside the plugin project, `Jellyfin.Plugin.Bract.Tests/` holds the xUnit tests and the page tests in `js/`, `Jellyfin.Plugin.Bract.Demo/` the demo render, `docs/` the MkDocs site, `skills/` the guides, and `tools/` the screenshot kit and frame benchmark, which never ship.

## C# Conventions

* Target `net10.0` with `Nullable` on, `TreatWarningsAsErrors` on, and `AnalysisMode` set to `AllEnabledByDefault`.
* Keep `jellyfin.ruleset` identical across plugins. Raise a rule change in every plugin at once.
* Suppress a rule only at the narrowest scope, with a reason, such as `[SuppressMessage("Usage", "CA2227", Justification = "Setter required for JSON deserialization")]`.
* Use file scoped namespaces in new files, `sealed` classes, and records for data.
* Name private fields `_camelCase`.
* End every async method name in `Async`, pass the `CancellationToken` through, and use `ConfigureAwait(false)` on every await.
* Guard public arguments with `ArgumentNullException.ThrowIfNull`.
* Log through `ILogger<T>` with static, named templates. Pass untrusted text through `FormatUtilities.SanitizeForLog`.
* Catch a specific exception, or filter with `when`. Rethrow `OperationCanceledException` when the token was cancelled.
* Check the token again right after a `SemaphoreSlim.WaitAsync(token)` returns. A wait cancelled just as a place frees can still take that place.
* Read the clock once in a method and reuse the value. Two reads can straddle a second and disagree.
* Take a `TimeProvider` wherever time decides an outcome, so a test can move it.
* Register the plugin's services in `PluginServiceRegistrator`, and take each through a constructor. Only `PluginConfigurationAccess` reads `Plugin.Instance`, so everything else reads and saves the configuration through it.
* A whole library is never a target. `ArtworkSources.KindOf` maps a `CollectionFolder` to no kind, `PreviewKind` leaves it out, and no profile offers library cells. `ArtworkItemKind.Library` stays only so a stored configuration with library cells still loads, and those cells are dropped on load. Name only series, seasons, episodes, films, videos, collections, folders, and playlists in any label, message, or comment.

### Groups

* A collection, folder, or playlist is a group, from `ArtworkItemKind.IsGroup`. Find what it holds with `ArtworkSources.MembersOf`, and read it only when a design asks, through the lazy `ArtworkSubject.Summary` and `GetMemberPosters`.
* A playlist keeps the order someone gave it, and every video in it, so it is never sorted and never cleared of specials.
* Lay posters out in `PosterComposer.Place`, which gives each its box, and decode each no larger than that box. The first poster is always the most prominent.
* Word a new subtitle fact in `SubtitleText`, from Jellyfin's own strings where it has them, in the language of the item's metadata. Keep the default of a new subtitle setting at what the design drew before it.

### Poster Layout

* Every element a poster draws on top of its canvas places itself through `PosterLayout`. The text claims first, then the logo, then the static graphic.
* A style's `MeasureTypography` reports every place its text lands, one rectangle each, such as both border lines on Frame or the sideways column and the number on Fade. Report text that is part of the artwork too, like Striped's sash, so the logo keeps off it. A style whose canvas sets a panel of its own artwork, like Split's poster, claims it in `RenderCanvas`.
* Measure and draw from one routine that takes a nullable canvas, so the measured area cannot drift from what is drawn.
* Report the ink of focal text, like Numeral's numeral, rather than the room it was sized for, so the logo can sit beside it. The base generator grows every reported area by the reach of the title's and subtitle's effects, from `Lettering.Reach`.
* The logo and the static graphic claim their rect grown by the reach of their shadow or bloom, from `Claimed`, so a later layer keeps clear of it. A shadow is cast from the image's own shape, and a bloom is a blurred rounded pool around its box.
* After changing a style's layout, render every style with **Show the logo** on, from temporary templates in `docs/examples/`, and look at each one before removing them.

### Fonts

* A font family name resolves through `FontCatalog`, uploaded first, then bundled, then the server's, with the nearest style when one is missing. Never call `SKFontManager` for a family directly.
* Bundled fonts sit in `Assets/Fonts/<Family>/` as embedded resources, each family with its `OFL.txt`. Add only fonts under the SIL Open Font License, and only static instances, since SkiaSharp 3.119 cannot vary a variable font.
* A new bundled family goes in `BundledFontsTests`, the README credit line, and the bundled fonts table in `docs/SETTINGS.md`, in the same commit.
* Uploaded fonts live in `fonts` in the `bract` data folder, through `UploadedFontStore`. An upload is a .ttf or .otf of at most 20 MB with a font header that Skia can load. It arrives as a multipart form, is named with `FileNameSanitizer`, kept in the folder with `PathContainment`, and written with `AtomicFile`. A refused upload returns one sentence that says why.

## JavaScript Conventions

* Bract is one menu page, `bract`. Its script calls `createBractApp`, which builds Stolon's tool app from `bractTools`, the one list of the tools.
* Each tool is an ES module whose default export calls `startBractPage(view, build)`. `build` calls `createBractPage`, which wraps Stolon's `createConfigPage`. A tool sets no Jellyfin tabs.
* Never use a top level `await` in a page script or `bract_shared.js`. The dashboard shows the first page it opens before such a module finishes, and the page never runs.
* Keep one handle for each Stolon component a page draws, such as a Preview Frame. Call `destroy` when the view is destroyed.
* Track unsaved changes with one `createChangeTracker` per page, passed to `page.guardUnsaved` and to `createBractSaveBar`.
* A save rejects with an Error or a sentence, and the Save Bar shows it as the failed line.
* Read the server's choices, defaults, labels, and help text from `Bract/SettingOptions`, so a setting's wording lives on its model in C#, as translation keys the server gives back in the viewer's language.
* Keep a stored value the page does not offer selectable, marked unavailable, rather than rewriting it.
* Save with a read, change, and write of the configuration, so a tool never overwrites what another tool edits.
* Use `const` and `let` in new code, never `var` in a new file. Arrow functions are fine for callbacks.
* Escape every value placed in HTML with `escapeHtml`, or set it with `textContent`.
* Report results with `shared.setStatus`, and errors with `shared.errorText`.
* Take every word a person reads from `t` in `bract_shared.js`, per [translations.md](translations.md). Build a plugin route that returns words with `withLanguage`.
* Register every poller and observer with the page handle so `viewhide` stops it.

## Inside Jellyfin

The plugin runs in Jellyfin's process. Its threads, memory, disk, and database are the server's, so a slow or stuck plugin slows every stream on the server. These rules keep its cost small and bounded. See [profiling.md](profiling.md) to measure a cost.

### Threads

* Never block on a task with `.Result`, `.Wait()`, or `GetAwaiter().GetResult()`. Await it all the way up.
* Never start long work with a bare `Task.Run` or a discarded `_ =` task. Hand it to a service or queue that owns it, logs its failure, and stops it on shutdown. A short call that catches its own failure, such as `ActivityLogger.Log`, is the exception.
* Never call `Thread.Sleep`. Wait with `Task.Delay` and the token.
* Stop every loop, wait, and child process when its token is cancelled, so Jellyfin never waits on the plugin to shut down.
* Hold a lock for the shortest time, and never across an `await`.

### Jellyfin Events

* A handler for a library, playback, session, or task event checks whether the event concerns it, queues the work, and returns. A library scan fires thousands of events, on Jellyfin's own thread.
* Batch or debounce what the handler queues, so a scan of 10,000 items is one pass and not 10,000.
* Never throw from a handler. Catch, log, and return.
* Subscribe in `StartAsync` and unsubscribe in `StopAsync` or `Dispose`. A handler left behind keeps its service alive and runs after it stops.

### Library Queries

* Narrow every `InternalItemsQuery` with `IncludeItemTypes`, a parent, or ids. Use `Recursive = true` only with one of those.
* Set `Limit` and page through anything that grows with the library. Never load a whole library into a list.
* Ask only for what the code reads. Leave `DtoOptions` fields and images off unless a page shows them.
* Ask once per run, not once per item. Use `PerRunLookup` when the answer does not change inside a run.

### Calls to Other Servers

* Send every call through `StolonHttp` or a named client from `IHttpClientFactory`. Never build an `HttpClient` per call.
* Give every call a timeout and the token. Retry only through `RetryPolicy` or `StolonRetryHandler`, with backoff, and stop calling a host that keeps failing with `CircuitBreaker`.
* Cap every response body, and stream a download through Stolon's stream helpers. Never read a large body into memory.
* Run independent calls with `ConcurrentTaskRunner`, with a limit that respects the other server.

### Child Processes

* Start a process with `UseShellExecute = false` and `ArgumentList`, never through a shell.
* Give every run a time limit, and end it with `Kill(entireProcessTree: true)` on a timeout or a cancel.
* Read its output and errors asynchronously while it runs, so a full pipe never stalls it.
* Track every process the plugin starts, and end it when its work ends or the plugin stops. Leave none running after a restart.
* Limit how many run at once.

### Background Work

* Put heavy or periodic work in a scheduled task through `PluginScheduledTask`, so an admin can see, move, and cancel it. A hosted service only reacts to events or holds a connection open.
* A loop in a hosted service waits with `PeriodicTimer` or `Task.Delay`, never a spin. Add jitter when it calls another server.
* A tool that is off costs nothing. It subscribes to no event, runs no timer, starts no process, and opens no file. Check the switch at start and on every settings change.
* Keep constructors and `StartAsync` cheap. The `Plugin` constructor builds services and loads no fonts or images. Never scan, call out, or open a large file while Jellyfin starts. Defer it to the first use or the first task run.
* Bound every queue, cache, and degree of parallelism. Nothing grows without a limit.
* Dispose every `SKBitmap`, `SKImage`, `SKSurface`, and `SKCanvas` a render makes, with `using`. Bound how many posters render at once, since each holds full size bitmaps, and never keep a finished bitmap after it is saved.

### Settings and Stored Data

* Save the settings only when a value changes, never in a loop or on a timer. Each save rewrites the file and tells every listener.
* Keep data that grows, such as history, logs, and state, out of the settings. Store it in the plugin's data folder with `JsonFileStore` or SQLite.
* Give every log, history, and cache a limit by count, size, or age, and prune it on a schedule.

### Footprint

* Add a package only when Stolon and Jellyfin have nothing for the need.
* Reference `Jellyfin.*` and `Microsoft.Extensions.*` packages for compiling only, with `ExcludeAssets` set to `runtime`. Jellyfin already loads them, and a second copy can clash with the server's.
* Ship no assembly, tool, or font that nothing uses.

### Pages

* Poll only while the page is shown and the browser tab is visible. Slow the poll down when nothing changes.
* Load a section's data when it opens, not when the page opens.
* Ask the server for one page of a list at a time, never the whole list.

## Security

* Every route on `ConfigurationController` needs `[Authorize(Policy = "RequiresElevation")]`, which the controller carries. Two routes are anonymous. `GET Generated/{token}` serves a picked choice, since Jellyfin downloads it with no user. It only resolves an unguessable token that expires, and never renders. `GET Translations` serves the pages' strings, which are not secret.
* Never add another anonymous route, and never let an anonymous route render, read a path, or list anything.
* Load preview images through `shared.fetchObjectUrl` or `ApiClient`, so the admin's credentials go with them. A bare `img.src` to a plugin route sends none.
* Treat **Font path** and **Graphic file path** as paths an admin typed. Read them only to draw, and never return their contents or list their folder.
* Keep files the plugin writes inside its data folder, `bract` under Jellyfin's data path, with `PathContainment` and `FileNameSanitizer`.
* Read `logos.json` with `JsonFileStore.TryLoad`, which moves a file that cannot be read aside before the next save, and never save over one another way.
* Pass every value from a request or an item through `FormatUtilities.SanitizeForLog` before logging it.
* Escape every value placed in HTML with `escapeHtml`.
* Never put a user's data in a URL, except an item id.

## Tests

Every source file has a test file. See [testing.md](testing.md) for each layer and how to write tests.

## Checklist

* [ ] Stolon's source and typings were searched, nothing here duplicates Stolon, and anything reusable went to Stolon first.
* [ ] Every class, method, function, and component has a header.
* [ ] Inline comments appear only above branches, and say why.
* [ ] Every changed source file has tests that pass, per [testing.md](testing.md).
* [ ] The [security](#security) rules hold.
* [ ] The [Inside Jellyfin](#inside-jellyfin) rules hold, and a tool that is off costs nothing.
* [ ] `dotnet build` shows no warnings.
