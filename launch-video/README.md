# Launch film

A 36 second film in 2560 x 1440 at 60 frames a second, made entirely in code, with no packages.

- `../website/engine.js` is a small WebGL 2 renderer: bevelled 3D shapes, studio lighting, text in 3D, and every frame averaged from 12 moments and lens positions for motion blur and depth of field.
- `film.js` is the film itself, cut to 128 beats a minute. Any frame can be drawn on its own.
- `sound.js` synthesises the soundtrack and every effect. The hits share their beat numbers with the cuts in `film.js`.
- `encode.js` turns both into an MP4 with the browser's own encoders.

Run these from this folder; they need Node and Chrome or Edge.

- `node render.mjs` renders the 1440p and 1080p films, the poster and the share picture into `../website/media`. About ten minutes.
- `node stills.mjs <folder> 16.5 44 72` saves a contact sheet of those beats.
- `node preview.mjs` serves the website at http://localhost:4173.
