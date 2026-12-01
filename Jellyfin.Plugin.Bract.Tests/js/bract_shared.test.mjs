// bract_shared.test.mjs
// Tests for the Bract page: the tools its sidebar lists, in order, with the dashboard first, and the color helpers the design pages share.

import { test } from 'node:test';
import assert from 'node:assert/strict';
import { existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { installPage, loadScript, pageView, sidebar, flush, paths } from './support.mjs';

globalThis.setTimeout = function () { return 1; };
globalThis.clearTimeout = function () {};

var EVERY_TOOL = ['Dashboard', 'Designs', 'Logos', 'Profiles', 'Settings'];

// openApp
// Builds the Bract page over a fresh view and returns the view.
async function openApp() {
    var page = installPage({});
    var view = pageView(page.dom, []);
    page.dom.document.documentElement.appendChild(view);
    var shared = await loadScript('bract_shared.js');
    shared.createBractApp(view);
    return view;
}

test('the sidebar lists the dashboard first, then each tool, then Settings', async function () {
    var view = await openApp();
    await flush();
    assert.deepEqual(sidebar(view).names, EVERY_TOOL);
});

test('the sidebar has its fold button', async function () {
    var view = await openApp();
    assert.ok(view.querySelector('.stolon-tool-shell-fold'));
});

test('every tool shows its own registered page', async function () {
    installPage({});
    var shared = await loadScript('bract_shared.js');
    assert.deepEqual(shared.bractTools().map(function (tool) { return tool.page; }), [
        'bract_dashboard', 'bract_posters', 'bract_logos', 'bract_profiles', 'bract_settings'
    ]);
});

test('no two tools share an icon', async function () {
    installPage({});
    var shared = await loadScript('bract_shared.js');
    var icons = shared.bractTools().map(function (tool) { return tool.icon; });
    assert.equal(new Set(icons).size, icons.length);
});

test('every tool page is in Web and names a controller that is there too', async function () {
    installPage({});
    var shared = await loadScript('bract_shared.js');
    var missing = [];
    shared.bractTools().forEach(function (tool) {
        var file = join(paths.configDir, tool.page + '.html');
        if (!existsSync(file)) { missing.push(tool.page + '.html'); return; }
        var controller = /data-controller="__plugin\/([^"]+)"/.exec(readFileSync(file, 'utf8'));
        if (!controller || !existsSync(join(paths.configDir, controller[1]))) missing.push(tool.page + ' controller');
    });
    assert.deepEqual(missing, []);
});

test('every tool page and its script are registered by the plugin', async function () {
    installPage({});
    var shared = await loadScript('bract_shared.js');
    var plugin = readFileSync(join(paths.configDir, '..', 'Plugin.cs'), 'utf8');
    var missing = [];
    shared.bractTools().forEach(function (tool) {
        [tool.page, tool.page + '.js'].forEach(function (name) {
            if (plugin.indexOf('"' + name + '"') < 0) missing.push(name);
        });
    });
    assert.deepEqual(missing, []);
});

test('every file in Web is registered by the plugin', function () {
    var plugin = readFileSync(join(paths.configDir, '..', 'Plugin.cs'), 'utf8');
    var build = readFileSync(join(paths.configDir, '..', '..', 'build.sh'), 'utf8');
    var files = ['bract.html', 'bract.js', 'bract_dashboard.html', 'bract_dashboard.js', 'bract_posters.html', 'bract_posters.js', 'bract_logos.html',
        'bract_logos.js', 'bract_profiles.html', 'bract_profiles.js', 'bract_settings.html', 'bract_settings.js', 'bract_shared.css', 'bract_shared.js'];
    files.forEach(function (file) {
        assert.ok(existsSync(join(paths.configDir, file)), file + ' is in Web');
        assert.ok(build.indexOf('Web/' + file + '"') >= 0, file + ' is checked by build.sh');
        var name = file.replace(/\.html$/, '');
        assert.ok(plugin.indexOf('"' + name + '"') >= 0 || plugin.indexOf('Web.' + file) >= 0, file + ' is registered');
    });
});

test('no section on a tool page shares its icon tile with another', function () {
    ['bract_posters', 'bract_logos', 'bract_profiles', 'bract_settings'].forEach(function (page) {
        var markup = readFileSync(join(paths.configDir, page + '.html'), 'utf8');
        var titles = (markup.match(/class="stolon-collapsible-title"/g) || []).length;
        var icons = Array.from(markup.matchAll(/stolon-collapsible-tile" aria-hidden="true"><span class="material-icons">([a-z_]+)</g)).map(function (m) { return m[1]; });
        assert.equal(icons.length, titles, page + ' has a tile for every section');
        assert.equal(new Set(icons).size, icons.length, page + ' has no icon twice');
    });
});

test('alphaPercent reads the opacity of an ARGB color, and a color with none is solid', async function () {
    installPage({});
    var shared = await loadScript('bract_shared.js');
    assert.equal(shared.alphaPercent('#FF112233'), 100);
    assert.equal(shared.alphaPercent('#80112233'), 50);
    assert.equal(shared.alphaPercent('#00112233'), 0);
    assert.equal(shared.alphaPercent('#112233'), 100);
});

test('withAlpha sets the opacity and keeps the color', async function () {
    installPage({});
    var shared = await loadScript('bract_shared.js');
    assert.equal(shared.withAlpha('#FF112233', 50), '#80112233');
    assert.equal(shared.withAlpha('#aabbcc', 0), '#00AABBCC');
    assert.equal(shared.withAlpha('', 100), '#FFFFFFFF');
});

test('sameId matches two spellings of one id', async function () {
    installPage({});
    var shared = await loadScript('bract_shared.js');
    assert.ok(shared.sameId('B6B83F06-4EB5-406F-AD05-492ABD7DEB6E', 'b6b83f064eb5406fad05492abd7deb6e'));
    assert.ok(!shared.sameId('a', 'b'));
});
