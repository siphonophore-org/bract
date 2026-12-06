# Testing

How to test this plugin, from a single method to a tool on a test server. A change is done when the tests for every layer it touches pass.

## The Rule

Every source file has tests, and every test proves that given inputs produce the expected output. A bug fix starts with a test that fails without the fix.

## Layers

Test each behavior at the lowest layer that can prove it. Go up a layer only for what the lower one cannot reach.

| Layer | Proves | Runs | Time |
| :--- | :--- | :--- | :--- |
| Unit | One class or function gives the right output for each input | `dotnet test` | Seconds |
| Render | A generator, composer, or frame scorer draws or ranks pixels as it should, on bitmaps built in the test | `dotnet test` | Seconds |
| Docs and templates | Every setting and style is in the docs, every example template loads, and nothing is spelled the British way | `dotnet test` | Seconds |
| JavaScript | Page logic, such as the tool list and what a card shows | `node --test` | Seconds |
| Demo render | Every template in `docs/examples/` still renders end to end | The **Render Demo Images** workflow, or `dotnet run` in the Demo project | Minutes |
| Page | A tool loads, saves, and shows its results | A test server | Minutes |

| A change to | Needs |
| :--- | :--- |
| A utility, model, rule, or setting | Unit |
| A poster style, the canvas, the overlay, text, or logo drawing | Render, then the demo render |
| A setting's label, a style, or an example template | Docs and templates |
| A page script | JavaScript, then Page |
| A page's markup or its CSS | Page |
| The Stolon version | Every layer |

## Layout

The C# tests sit in one flat folder, `Jellyfin.Plugin.Bract.Tests/`, one file per subject. The page tests sit in `js/` inside it.

| Source | Test |
| :--- | :--- |
| `Jellyfin.Plugin.Bract/Utilities/GridComposer.cs` | `Jellyfin.Plugin.Bract.Tests/GridComposerTests.cs` |
| `Jellyfin.Plugin.Bract/Services/Artwork/LogoDesignStore.cs` | `Jellyfin.Plugin.Bract.Tests/LogoDesignStoreTests.cs` |
| `docs/SETTINGS.md` | `Jellyfin.Plugin.Bract.Tests/DocumentationTests.cs` |
| `Jellyfin.Plugin.Bract/Web/bract_shared.js` | `Jellyfin.Plugin.Bract.Tests/js/bract_shared.test.mjs` |

## C# Tests

Tests use xUnit with plain `Assert`. The test project references NSubstitute, and no test uses it. Write a fake by hand when a test needs one.

```csharp
/// <summary>
/// The cells share the space evenly, so a grid reads as a grid rather than as one large frame
/// beside some small ones.
/// </summary>
[Fact]
public void TheCellsAreEvenlySized()
{
    var frames = Frames(4);

    ...
}
```

### Naming and Comments

* Name the class `<Subject>Tests` and each method as a sentence about the behavior, such as `EveryFrameIsDrawn`.
* Give the class a summary of what its subject must guarantee.
* Give each test a summary of what it proves and why it matters.

### Writing a Test

* Arrange, act, and assert, separated by blank lines.
* Assert one behavior per test. Several asserts are fine when they check one outcome.
* Use `[Theory]` with `[InlineData]` for one rule over several inputs.
* Test the edges. Null, empty, the largest value, a cancelled token, a missing file, and a damaged file.
* Build bitmaps in the test with SkiaSharp and dispose them. Never read a video or a frame from disk.
* Use `LogoDesignStore`'s in memory constructor, or a temp folder deleted in `Dispose`, for anything that stores designs.
* Never sleep. Pass a clock or a delay in, and control it from the test.
* A test that fails once in many runs has found a race. Fix the source or the test.
* A test never reaches the network or a Jellyfin server.

```bash
dotnet test
```

## JavaScript Tests

JS tests run on node's own test runner with Stolon's fake DOM and no dependencies.

```js
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { installPage, loadScript } from './support.mjs';

test('alphaPercent reads the opacity of an ARGB color', async function () {
    installPage({});
    var shared = await loadScript('bract_shared.js');
    assert.equal(shared.alphaPercent('#80112233'), 50);
});
```

```bash
node --test 'Jellyfin.Plugin.Bract.Tests/js/*.test.mjs'
```

* Name each test as a sentence about the behavior.
* Test logic, not layout. Move logic out of event handlers into exported functions so a test can call them.
* Use Stolon's `fake-dom.mjs` when a function needs elements.
* The tests load Stolon's bundle from `../stolon/dist/`, or from `STOLON_ROOT` when it is set, as in CI. Keep that checkout on the Stolon version the csproj names, or the tests run against a different Stolon than the plugin ships.
* `loader.mjs` maps each `./configurationpage?name=` import to the file in `Web/`, and `bract_stolon.js` to Stolon's bundle.
* Test a page through `installPage` and `loadScript` in `support.mjs`. `installPage` installs the fake DOM and the Jellyfin globals, and `loadScript` imports a script from `Web/`.
* Answer the page's requests through `installPage`, with `config`, `libraries`, and `routes`, and assert on the requests it recorded.
* Read a status line with `statusText`, which leaves out the icon Stolon adds.
* `bract_shared.test.mjs` holds the checks every tool must pass. Each tool has its own registered page and its own icon, every file in `Web/` is registered by the plugin, and no two sections on a tool share an icon tile.
* Assert on what a Stolon component shows or saves, such as its text and the saved config. Never assert on Stolon's inner markup beyond a documented class.

The **Test Plugin** workflow runs `dotnet test` and then these tests on every push and pull request to `main` and `unstable`, against the Stolon release the csproj names, checked out and bundled beside the plugin.

## Page Scripts

Check every changed page script parses, then load the page.

```bash
for f in Jellyfin.Plugin.Bract/Web/*.js; do node --check "$f"; done
```

* Confirm every name a page imports from `bract_shared.js` is exported there, and every name `bract_shared.js` imports is in Stolon's typings, `assets/stolon.d.ts` in the package.
* Install the build on a test server, per [documentation.md](documentation.md#installing-a-build-by-hand), and open each changed tool. Reload the page after installing, since the dashboard caches scripts.
* On each tool, change a field, save, reload, and check the value stayed. Check the browser console shows no errors.

### Harness

A page can be checked in a harness before it goes to a test server, and the docs screenshots come from one, the kit in [`tools/screenshots/`](../tools/screenshots/README.md). A harness proves little unless it renders the way the dashboard does.

* Load Jellyfin's real stylesheets from its `jellyfin-web` folder. Load the two `index.html` links first, then the chunk stylesheets, then `themes/dark/theme.css`. Leave out the book player chunk, which sets the root font size to 82 percent, and the TV layout chunk, since the dashboard loads neither. Stolon's CSS alone hides real bugs.
* Mimic the upgrades Jellyfin's `emby-input`, `emby-select`, `emby-checkbox`, and `emby-button` elements make when they attach, including the label and arrow they insert.
* Answer the plugin's routes with the plugin's own code, such as `SettingOptions`, `PreviewService`, and `FontCatalog`, so labels and previews are real. Stub only Jellyfin's own calls, with generic data.
* Click through like a user. Type real keystrokes into every picker, open every tool, every tab inside one, every collapsible, every dialog, and every sidecar, at 1280 and 375 px wide, and look at each screenshot.
* Type part of a real name into every lookup field, such as **Assigned items**, and check the list finds it.
* Never call work done from a harness alone. Install the build on a test server and check every changed tool there after a hard reload.

## Demo Render

The Demo project renders every template in `docs/examples/` with the plugin's own generators and writes the images beside them. It draws every logo example, `docs/examples/Logos/*/Logo.json`, for four made-up show names too. Templates in a group folder, such as `docs/examples/WordArt/` and `docs/examples/WithLogo/`, are not counted among any style's two examples. A template's `withoutLogo` draws it for a show with no logo, and its `textLogo` names the logo example that draws the text logo. `.github/workflows/demo-images.yaml` runs it on every push to `unstable` that changes a style, a template, a logo example, or the bundled fonts, and commits the images that changed to `unstable`. Start it by hand from the Actions tab to render at any other time. Run it yourself to look at a change before pushing, and leave the committing to the workflow, since a render on another system draws text a little differently.

```bash
cd Jellyfin.Plugin.Bract.Demo && dotnet run
```

* Run it after any change to how a style draws, and look at the images that changed.
* A template or logo example that fails to render fails the whole run, here and in the workflow, and the log names it.
* The Demo project runs outside a server, so it brings SkiaSharp's Linux native library itself with `SkiaSharp.NativeAssets.Linux`, as the test project does. A server supplies its own. When the plugin's SkiaSharp version changes, change both to match.
* Every template and logo example names bundled fonts only, so the images match on any server. Never name a font a server may lack.
* Run it again whenever a template or the bundled fonts change, since the docs show these images as the plugin's output.
* Commit the images only when the change meant to alter them. Before a stable release they are committed on `unstable`, per [release.md](release.md#before-the-release).

## Checklist

* [ ] Every changed source file has tests.
* [ ] A bug fix has a test that fails without it.
* [ ] Edges are covered, including null, empty, cancelled, missing, and damaged.
* [ ] `dotnet test` passes.
* [ ] The JS tests pass.
* [ ] Every changed page script passes `node --check`, and its tool was opened on a test server.
* [ ] The demo render ran for any change to how a style draws.
