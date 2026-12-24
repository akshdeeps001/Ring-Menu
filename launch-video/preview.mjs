// node preview.mjs   serves the website at http://localhost:4173
import { serve } from './chrome.mjs'; import path from 'node:path'; import { fileURLToPath } from 'node:url';
const { port } = await serve(path.join(path.dirname(fileURLToPath(import.meta.url)), '../website'), 4173); console.log('http://localhost:' + port);
