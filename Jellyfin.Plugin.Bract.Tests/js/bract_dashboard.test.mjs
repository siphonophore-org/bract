// bract_dashboard.test.mjs
// Tests for the Dashboard tool: what each card says for what the server answered, and that a failed read marks its own card alone.

import { test } from 'node:test';
import assert from 'node:assert/strict';
import { installPage, loadScript, flush } from './support.mjs';

globalThis.setTimeout = function () { return 1; };
globalThis.clearTimeout = function () {};

// library
// Builds a virtual folder whose image fetchers for one kind of item are the given names.
function library(name, fetchers) {
    return { Name: name, LibraryOptions: { TypeOptions: [{ Type: 'Episode', ImageFetchers: fetchers }] } };
}

// loadDashboard
// Loads the dashboard script once the strings have arrived, so its cards read them.
async function loadDashboard(opts) {
    var page = installPage(opts || {});
    var view = page.dom.el('div', {}, [page.dom.el('div', { id: 'dashboardCards' }), page.dom.el('div', { id: 'dashboardStatus' })]);
    page.dom.document.documentElement.appendChild(view);
    var shared = await loadScript('bract_shared.js');
    shared.startBractPage(view, function () {});
    await flush();
    return { page: page, view: view, dashboard: await loadScript('bract_dashboard.js') };
}

test('a library draws with Bract when any kind of item lists it as an image fetcher', async function () {
    var loaded = await loadDashboard();
    assert.ok(loaded.dashboard.drawsWithBract(library('Shows', ['TheMovieDb', 'Bract'])));
    assert.ok(!loaded.dashboard.drawsWithBract(library('Films', ['TheMovieDb'])));
    assert.ok(!loaded.dashboard.drawsWithBract({ Name: 'Music' }));
});

test('the libraries card counts the libraries that draw with Bract and names them', async function () {
    var loaded = await loadDashboard();
    var card = loaded.dashboard.librariesCard([library('Shows', ['Bract']), library('Films', []), library('Anime', ['Bract'])]);
    assert.equal(card.value, 2);
    assert.equal(card.valueLabel, 'of 3');
    assert.equal(card.status, 'On');
    assert.equal(card.statusColor, 'green');
    assert.equal(card.detail, 'Shows, Anime');
    assert.deepEqual(card.segments.map(function (part) { return part.value; }), [2, 1]);
});

test('the libraries card says where to turn Bract on when no library draws with it', async function () {
    var loaded = await loadDashboard();
    var card = loaded.dashboard.librariesCard([library('Films', [])]);
    assert.equal(card.value, 0);
    assert.equal(card.status, 'Off');
    assert.equal(card.detail, "Turn Bract on under Image Fetchers in a library's settings.");
});

test('a card whose read failed says so', async function () {
    var loaded = await loadDashboard();
    var d = loaded.dashboard;
    [d.librariesCard(null), d.designsCard({ title: 'Designs' }, null, [], false), d.designsCard({ title: 'Designs' }, [], null, false), d.profilesCard(null), d.fontsCard(null)].forEach(function (card) {
        assert.equal(card.status, 'Error');
        assert.equal(card.statusColor, 'red');
        assert.equal(card.detail, 'Could not be read.');
    });
});

// PROFILES
// One profile that makes a primary with design a and a second design b, and a logo with logo design l. Its thumb is off.
var PROFILES = [{ Name: 'Default', Slots: [
    { Kind: 'Series', Slot: 'Primary', Enabled: true, DesignId: 'a', SecondaryDesignId: 'B', TertiaryDesignId: '00000000-0000-0000-0000-000000000000' },
    { Kind: 'Series', Slot: 'Thumb', Enabled: false, DesignId: 'c' },
    { Kind: 'Series', Slot: 'Logo', Enabled: true, DesignId: 'l' }
] }];

test('a designs card splits its designs into the ones a profile draws with and the rest', async function () {
    var loaded = await loadDashboard();
    var card = loaded.dashboard.designsCard({ icon: 'palette', title: 'Designs', tool: 'designs' }, [{ Id: 'a', Name: 'Default' }, { Id: 'b', Name: 'Anime' }, { Id: 'c', Name: 'Spare' }], PROFILES, false);
    assert.equal(card.value, 3);
    assert.equal(card.status, 'In use');
    assert.equal(card.detail, 'Default, Anime, Spare');
    assert.equal(card.tool, 'designs');
    assert.deepEqual(card.segments.map(function (part) { return [part.label, part.value]; }), [['In use', 2], ['Unused', 1]]);
});

test('a logo design counts as in use only through a logo, and a poster design never through one', async function () {
    var loaded = await loadDashboard();
    var logos = loaded.dashboard.designsCard({ title: 'Logos' }, [{ Id: 'l', Name: 'Default' }, { Id: 'a', Name: 'Other' }], PROFILES, true);
    assert.deepEqual(logos.segments.map(function (part) { return part.value; }), [1, 1]);
    var posters = loaded.dashboard.designsCard({ title: 'Designs' }, [{ Id: 'l', Name: 'Default' }], PROFILES, false);
    assert.equal(posters.status, 'Unused');
    assert.equal(posters.statusColor, 'gray');
});

test('a logo design a made poster draws its text logo with counts as in use', async function () {
    var loaded = await loadDashboard();
    var logos = [{ Id: 'l', Name: 'Default' }, { Id: 'm', Name: 'Neon' }, { Id: 'n', Name: 'Spare' }];
    var posters = [{ Id: 'a', Settings: { ShowLogo: true, LogoFallback: 'Text', LogoTextDesign: 'M' } }, { Id: 'c', Settings: { ShowLogo: true, LogoTextDesign: 'n' } }];
    var card = loaded.dashboard.designsCard({ title: 'Logos' }, logos, PROFILES, true, posters);
    assert.deepEqual(card.segments.map(function (part) { return part.value; }), [2, 1]);

    var nothing = [{ Id: 'a', Settings: { ShowLogo: true, LogoFallback: 'Nothing', LogoTextDesign: 'm' } }];
    assert.equal(loaded.dashboard.drawsTextLogo(logos[1], logos, nothing, loaded.dashboard.madeSlots(PROFILES)), false);

    var removed = [{ Id: 'a', Settings: { ShowLogo: true, LogoTextDesign: 'gone' } }];
    assert.equal(loaded.dashboard.drawsTextLogo(logos[0], logos, removed, loaded.dashboard.madeSlots(PROFILES)), true);
});

test('the profiles card charts how many kinds of item get each image', async function () {
    var loaded = await loadDashboard();
    var card = loaded.dashboard.profilesCard(PROFILES);
    assert.equal(card.value, 1);
    assert.equal(card.status, 'On');
    assert.equal(card.detail, 'Default');
    assert.deepEqual(card.bars.map(function (bar) { return [bar.label, bar.value]; }), [['Primary', 1], ['Thumb', 0], ['Logo', 1], ['Backdrop', 0]]);
    assert.equal(loaded.dashboard.profilesCard([{ Name: 'Default', Slots: [{ Slot: 'Primary', Enabled: false }] }]).status, 'Off');
});

test('the fonts card splits the fonts by where they come from', async function () {
    var loaded = await loadDashboard();
    var card = loaded.dashboard.fontsCard([{ family: 'A', source: 'Uploaded' }, { family: 'B', source: 'Bundled' }, { family: 'C', source: 'Bundled' }, { family: 'D', source: 'System' }]);
    assert.equal(card.value, 4);
    assert.equal(card.status, '1 uploaded');
    assert.deepEqual(card.segments.map(function (part) { return [part.label, part.value]; }), [['Uploaded', 1], ['Bundled', 2], ['Server', 1]]);
    assert.equal(card.tool, 'settings');
});
