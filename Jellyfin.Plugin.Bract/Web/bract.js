// bract.js
// The page the menu opens. It builds Stolon's tool app with every Bract tool, the dashboard first.

import { createBractApp } from './configurationpage?name=bract_shared.js';

export default function (view) {
    createBractApp(view);
}
