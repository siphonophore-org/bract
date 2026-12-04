// bract_dashboard.js
// The Dashboard tool: one status card for the libraries that draw with Bract, and one each for the designs, the logo designs, the profiles, and the fonts. Each card charts what it counts, and opens the tool it sums up. The page only reads.

import {
    createBractPage,
    startBractPage,
    createStatusCardGrid,
    openTool,
    sameId,
    PROVIDER_NAME,
    t
} from './configurationpage?name=bract_shared.js';

// bract_dashboard
// Builds the page once the strings have loaded.
export default function (view) {
    startBractPage(view, build);
}

// namesLine
// Lists the names of a set of records on one line, for a card's detail.
//
// Inputs
// records [Array<object>]: The records, each with a Name.
//
// Output
// [string]: The names, separated by commas.
export function namesLine(records) {
    return (records || []).map(function (record) { return record.Name; }).filter(Boolean).join(', ');
}

// drawsWithBract
// Says whether a library has Bract among the image fetchers of any kind of item.
//
// Inputs
// library [object]: A virtual folder, as the server lists it.
//
// Output
// [boolean]: Whether Bract is turned on for it.
export function drawsWithBract(library) {
    var types = (library && library.LibraryOptions && library.LibraryOptions.TypeOptions) || [];
    return types.some(function (type) {
        return (type.ImageFetchers || []).indexOf(PROVIDER_NAME) >= 0;
    });
}

// failedCard
// Marks a card whose read failed, with an empty chart so it keeps the shape of the cards beside it.
//
// Inputs
// card [object]: The card's icon, title, and tool.
//
// Output
// [object]: The status card's options.
function failedCard(card) {
    return Object.assign(card, { value: '—', status: t.tr('HeaderError'), statusColor: 'red', detail: t.tr('DashboardLoadFailed'), segments: [] });
}

// librariesCard
// Sums up the libraries: how many draw with Bract, out of how many there are, as one bar split into on and off.
//
// Inputs
// libraries [Array<object>]: The server's virtual folders, or null when they could not be read.
//
// Output
// [object]: The status card's options.
export function librariesCard(libraries) {
    var card = { icon: 'video_library', title: t.tr('HeaderLibraries') };
    if (!libraries) return failedCard(card);
    var on = libraries.filter(drawsWithBract).length;
    card.value = on;
    card.valueLabel = t.format('DashboardOfTotal', libraries.length);
    card.legend = true;
    card.segments = [
        { label: t.tr('StatusOn'), value: on, color: 'green' },
        { label: t.tr('Off'), value: libraries.length - on, color: 'gray' }
    ];
    if (!on) return Object.assign(card, { status: t.tr('Off'), statusColor: 'gray', detail: t.tr('DashboardNoLibraries') });
    return Object.assign(card, { status: t.tr('StatusOn'), statusColor: 'green', detail: namesLine(libraries.filter(drawsWithBract)) });
}

// SLOT_COLORS
// Each image a profile can make, with the color of its column on the Profiles card.
var SLOT_COLORS = [
    { slot: 'Primary', color: 'blue' },
    { slot: 'Thumb', color: 'purple' },
    { slot: 'Logo', color: 'teal' },
    { slot: 'Backdrop', color: 'orange' }
];

// madeSlots
// Lists every image the profiles make: each assignment whose Generate is on.
//
// Inputs
// profiles [Array<object>]: The profiles.
//
// Output
// [Array<object>]: The assignments that are on, across every profile.
export function madeSlots(profiles) {
    var made = [];
    (profiles || []).forEach(function (profile) {
        (profile.Slots || []).forEach(function (assignment) {
            if (assignment && assignment.Enabled) made.push(assignment);
        });
    });
    return made;
}

// usedBy
// Says whether a design draws any image the profiles make. A logo design draws logos, and a poster design every other image.
//
// Inputs
// design [object]: The design, with its Id.
// made [Array<object>]: The assignments that are on, from madeSlots.
// logo [boolean]: Whether the design is a logo design.
//
// Output
// [boolean]: Whether an assignment names the design first, second, or third.
export function usedBy(design, made, logo) {
    return made.some(function (assignment) {
        if ((assignment.Slot === 'Logo') !== !!logo) return false;
        return [assignment.DesignId, assignment.SecondaryDesignId, assignment.TertiaryDesignId].some(function (id) {
            return !!id && sameId(id, design.Id);
        });
    });
}

// drawsTextLogo
// Says whether a logo design draws the name on a poster: a poster design the profiles make shows the logo, falls back to text when there is none, and names this logo design, or names none or a removed one while this is the first.
//
// Inputs
// logoDesign [object]: The logo design, with its Id.
// logos [Array<object>]: Every logo design, first first.
// posterDesigns [Array<object>]: The poster designs, with their Settings.
// made [Array<object>]: The assignments that are on, from madeSlots.
//
// Output
// [boolean]: Whether a poster draws its text logo with the logo design.
export function drawsTextLogo(logoDesign, logos, posterDesigns, made) {
    return (posterDesigns || []).some(function (poster) {
        var settings = poster.Settings || {};
        if (!settings.ShowLogo || settings.LogoFallback === 'Nothing' || !usedBy(poster, made, false)) return false;
        var named = logos.some(function (l) { return sameId(l.Id, settings.LogoTextDesign); });
        return named ? sameId(settings.LogoTextDesign, logoDesign.Id) : !!logos[0] && sameId(logos[0].Id, logoDesign.Id);
    });
}

// designsCard
// Sums up one set of designs: how many there are, as one bar split into the ones a profile draws with and the ones none does. A logo design also counts when a poster draws its text logo with it.
//
// Inputs
// card [object]: The card's icon, title, and tool.
// designs [Array<object>]: The designs, or null when they could not be read.
// profiles [Array<object>]: The profiles, or null when they could not be read.
// logo [boolean]: Whether these are logo designs.
// posterDesigns [Array<object>]: For logo designs, the poster designs, whose text logos use them.
//
// Output
// [object]: The status card's options, with tool for the tool it opens.
export function designsCard(card, designs, profiles, logo, posterDesigns) {
    if (!designs || !profiles) return failedCard(card);
    var made = madeSlots(profiles);
    var used = designs.filter(function (design) {
        return usedBy(design, made, logo) || (logo && drawsTextLogo(design, designs, posterDesigns, made));
    }).length;
    return Object.assign(card, {
        value: designs.length,
        status: used ? t.tr('StatusInUse') : t.tr('StatusUnused'),
        statusColor: used ? 'green' : 'gray',
        detail: namesLine(designs),
        legend: true,
        segments: [
            { label: t.tr('StatusInUse'), value: used, color: logo ? 'teal' : 'blue' },
            { label: t.tr('StatusUnused'), value: designs.length - used, color: 'gray' }
        ]
    });
}

// profilesCard
// Sums up the profiles: how many there are, with a column for each image and how many kinds of item get it. It is on while any image is made.
//
// Inputs
// profiles [Array<object>]: The profiles, or null when they could not be read.
//
// Output
// [object]: The status card's options, with tool for the tool it opens.
export function profilesCard(profiles) {
    var card = { icon: 'assignment', title: t.tr('TabProfiles'), tool: 'profiles' };
    if (!profiles) return failedCard(card);
    var made = madeSlots(profiles);
    return Object.assign(card, {
        value: profiles.length,
        status: made.length ? t.tr('StatusOn') : t.tr('Off'),
        statusColor: made.length ? 'green' : 'gray',
        detail: namesLine(profiles),
        bars: SLOT_COLORS.map(function (entry) {
            return { label: t.tr(entry.slot), value: made.filter(function (assignment) { return assignment.Slot === entry.slot; }).length, color: entry.color };
        })
    });
}

// fontsCard
// Sums up the fonts: how many there are, as one bar split into uploaded, bundled, and installed on the server.
//
// Inputs
// fonts [Array<object>]: Every font family with its source, or null when they could not be read.
//
// Output
// [object]: The status card's options, with tool for the tool it opens.
export function fontsCard(fonts) {
    var card = { icon: 'font_download', title: t.tr('HeaderFonts'), tool: 'settings' };
    if (!fonts) return failedCard(card);
    function from(source) { return fonts.filter(function (font) { return font.source === source; }).length; }
    var uploaded = from('Uploaded');
    return Object.assign(card, {
        value: fonts.length,
        status: t.format('DashboardUploadedCount', uploaded),
        statusColor: uploaded ? 'blue' : 'gray',
        detail: t.tr('DashboardFontsLine'),
        legend: true,
        segments: [
            { label: t.tr('GroupUploaded'), value: uploaded, color: 'blue' },
            { label: t.tr('LabelBundled'), value: from('Bundled'), color: 'purple' },
            { label: t.tr('TabServer'), value: from('System'), color: 'gray' }
        ]
    });
}

// build
// Builds the page and wires it through createBractPage.
//
// Inputs
// view [HTMLElement]: The page element.
function build(view) {
    'use strict';

    var shared = null;
    var grid = null;

    // quiet
    // Turns a failed read into null, so one card says it failed and the rest still draw.
    function quiet(promise) {
        return promise.then(function (value) { return value; }, function () { return null; });
    }

    // read
    // Reads one of the plugin's routes as JSON.
    function read(path) {
        return ApiClient.ajax({ type: 'GET', url: ApiClient.getUrl(path), dataType: 'json' });
    }

    // render
    // Reads everything the cards show and draws them.
    function render() {
        Promise.all([
            quiet(ApiClient.getVirtualFolders()),
            quiet(shared.getConfig()),
            quiet(read('Bract/Logos')),
            quiet(read('Bract/Fonts'))
        ]).then(function (results) {
            var config = results[1];
            var profiles = config && (config.Profiles || []);
            var cards = [
                librariesCard(results[0]),
                designsCard({ icon: 'palette', title: t.tr('TabDesigns'), tool: 'designs' }, config && (config.PosterConfigurations || []), profiles, false),
                designsCard({ icon: 'branding_watermark', title: t.tr('TabLogos'), tool: 'logos' }, results[2], profiles, true, config && (config.PosterConfigurations || [])),
                profilesCard(profiles),
                fontsCard(results[3])
            ].map(function (card) {
                if (card.tool) {
                    var tool = card.tool;
                    card.onClick = function () { openTool(view, tool); };
                }
                return card;
            });
            if (grid) grid.setCards(cards);
        });
    }

    var page = createBractPage(view, {
        bind: function () {
            grid = createStatusCardGrid({ cards: [] });
            view.querySelector('#dashboardCards').appendChild(grid.element);
        },
        load: render
    });
    shared = page.shared;
}
