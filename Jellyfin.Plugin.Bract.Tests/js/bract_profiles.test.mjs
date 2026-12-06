// bract_profiles.test.mjs
// Tests for the Profiles tool's item lookups: each asks the server for a page or a batch, never the whole library.

import { test } from 'node:test';
import assert from 'node:assert/strict';
import { installPage, loadScript } from './support.mjs';

globalThis.setTimeout = function () { return 1; };
globalThis.clearTimeout = function () {};

// loadProfiles
// Loads the Profiles script, so a test calls its exports.
async function loadProfiles() {
    installPage({});
    return loadScript('bract_profiles.js');
}

// ids
// Builds count made-up item ids.
function ids(count) {
    var out = [];
    for (var i = 0; i < count; i++) out.push('id' + i);
    return out;
}

test('a search asks for one page of one kind of item by what was typed', async function () {
    var profiles = await loadProfiles();
    var query = profiles.searchQuery('Series', 'and', 0);
    assert.equal(query.IncludeItemTypes, 'Series');
    assert.equal(query.SearchTerm, 'and');
    assert.equal(query.Recursive, true);
    assert.equal(query.Limit, 20);
});

test('a search asks for a few more to make up for items another profile holds, and no more than 100', async function () {
    var profiles = await loadProfiles();
    assert.equal(profiles.searchQuery('Movie', 'a', 5).Limit, 25);
    assert.equal(profiles.searchQuery('Movie', 'a', 5000).Limit, 100);
    assert.equal(profiles.searchQuery('Movie', 'a', -3).Limit, 20);
});

test('assigned items are read back by id in batches of 50, each id once', async function () {
    var profiles = await loadProfiles();
    var queries = profiles.assignedQueries('MusicVideo,Video', ids(120).concat(['id0', 'id1']));
    assert.equal(queries.length, 3);
    assert.deepEqual(queries.map(function (q) { return q.Ids.split(',').length; }), [50, 50, 20]);
    assert.ok(queries.every(function (q) { return q.IncludeItemTypes === 'MusicVideo,Video'; }));
});

test('no request reads assigned items back when nothing is assigned', async function () {
    var profiles = await loadProfiles();
    assert.deepEqual(profiles.assignedQueries('Series', []), []);
    assert.deepEqual(profiles.assignedQueries('Series', null), []);
});

test('the count of a kind of item asks for no items', async function () {
    var profiles = await loadProfiles();
    var query = profiles.countQuery('BoxSet');
    assert.equal(query.IncludeItemTypes, 'BoxSet');
    assert.equal(query.Limit, 0);
});

test('a picked item is remembered once, so it is found again by its id', async function () {
    var profiles = await loadProfiles();
    var known = [{ Id: 'a', Name: 'Andor' }];
    profiles.rememberItems(known, [{ Id: 'a', Name: 'Andor' }, { Id: 'b', Name: 'Blue Eye Samurai' }, null]);
    assert.deepEqual(known.map(function (item) { return item.Id; }), ['a', 'b']);
});
