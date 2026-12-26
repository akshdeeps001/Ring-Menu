// https://ring-menu.vercel.app/api/feedback. Every message becomes a text file in the project's private Blob store: Vercel, Storage.
import { put } from '@vercel/blob';
import { make } from './_feedback.mjs';
export const POST = make((name, text) => put(name, text, { access: 'private', addRandomSuffix: true, contentType: 'text/plain; charset=utf-8' }));
