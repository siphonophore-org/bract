// bract_settings.test.mjs
// Tests for the Settings tool's import: which files it takes as an Artwork Generator export, and what it says about the rest.

import { test } from 'node:test';
import assert from 'node:assert/strict';
import { installPage, loadScript, strings } from './support.mjs';

globalThis.setTimeout = function () { return 1; };
globalThis.clearTimeout = function () {};

// EXPORT
// The smallest export the import takes.
var EXPORT = { format: 'BractExport', formatVersion: 1, configuration: { PosterConfigurations: [{ Name: 'Default' }], Profiles: [] }, logos: [{ Name: 'Default' }] };

// problemOf
// Loads the Settings script and checks one file with it.
async function problemOf(file) {
    installPage({});
    var settings = await loadScript('bract_settings.js');
    return settings.exportProblem(file);
}

test('an Artwork Generator export is taken', async function () {
    assert.equal(await problemOf(EXPORT), null);
});

test('a file that is not an export is refused', async function () {
    assert.equal(await problemOf(null), 'ErrorImportNotExport');
    assert.equal(await problemOf({ name: 'Bold Title', settings: {} }), 'ErrorImportNotExport');
    assert.equal(await problemOf(Object.assign({}, EXPORT, { format: 'Other' })), 'ErrorImportNotExport');
    assert.equal(await problemOf(Object.assign({}, EXPORT, { formatVersion: undefined })), 'ErrorImportNotExport');
});

test('an export with no designs or no logo designs is refused', async function () {
    assert.equal(await problemOf(Object.assign({}, EXPORT, { configuration: { PosterConfigurations: [] } })), 'ErrorImportNotExport');
    assert.equal(await problemOf(Object.assign({}, EXPORT, { configuration: null })), 'ErrorImportNotExport');
    assert.equal(await problemOf(Object.assign({}, EXPORT, { logos: [] })), 'ErrorImportNotExport');
});

test('an export in a newer format says to update', async function () {
    assert.equal(await problemOf(Object.assign({}, EXPORT, { formatVersion: 2 })), 'ErrorImportNewer');
});

test('every answer the import gives has a string', function () {
    ['ErrorImportNotExport', 'ErrorImportNewer', 'ErrorImportExport', 'ConfirmImportExport', 'ToastExportImported'].forEach(function (key) {
        assert.ok(strings[key], key);
    });
});
