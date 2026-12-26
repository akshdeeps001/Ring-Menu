// Takes one message from /feedback/, checks it, and gives it to `save`. No address or anything else about the sender is kept.
const KINDS = { problem: 'Problem', idea: 'Idea', ring: 'Ring for the gallery', other: 'Something else' }, SITE = 'https://ring-menu.vercel.app';
const line = (v, max) => String(v ?? '').replace(/[\p{Cc}\p{Cf}\u2028\u2029]+/gu, ' ').trim().slice(0, max);
const many = (v, max) => String(v ?? '').replace(/\r\n?/g, '\n').replace(/[^\P{Cc}\n\t]/gu, '').trim().slice(0, max);
const say = (status, error) => Response.json(error ? { error } : { ok: true }, { status, headers: { 'Cache-Control': 'no-store' } });

export function make(save, now = () => Date.now()) {
  const seen = new Map(); let day = '', today = 0;     // in memory only: a brake on floods, not a record
  return async function POST(request) {
    const from = request.headers.get('origin'); if (from && from !== SITE && from !== new URL(request.url).origin) return say(403, 'Send this from the Ring Menu site.');
    if (!/^application\/json\b/.test(request.headers.get('content-type') || '')) return say(415, 'Send this from the form.');
    if (+request.headers.get('content-length') > 20000) return say(413, 'That is too long.');
    let b; try { const t = await request.text(); if (t.length > 20000) return say(413, 'That is too long.'); b = JSON.parse(t); } catch (e) { return say(400, 'The message didn’t arrive in one piece. Try again.'); }
    if (!b || typeof b !== 'object' || !Object.hasOwn(KINDS, b.kind)) return say(400, 'Choose what this is about.');
    if (b.website) return say(200);                    // a field people never see, which spam programs fill in
    const message = many(b.message, 4000), ring = line(b.ring, 2100);
    if (ring && !/^(https:\/\/ring-menu\.vercel\.app\/add\/#|ringmenu:)[\w-]+$/.test(ring)) return say(400, 'That isn’t a ring link. In Ring Menu, choose Share, then Copy link.');
    if (b.kind === 'ring' ? !ring : message.length < 3) return say(400, b.kind === 'ring' ? 'Paste the link to your ring.' : 'Write a few words first.');
    const t = now(), who = line((request.headers.get('x-forwarded-for') || '').split(',')[0], 60), times = (seen.get(who) || []).filter((x) => t - x < 6e5);
    if (seen.size > 5000) seen.clear();
    const date = new Date(t).toISOString(); if (date.slice(0, 10) !== day) { day = date.slice(0, 10); today = 0; }
    if (times.length >= 5 || today >= 200) return say(429, 'That’s a lot of messages. Try again in a while.');
    const text = [KINDS[b.kind], '', message || '(no message)', '', ...(ring ? ['Ring: ' + ring] : []), 'Reply to: ' + (line(b.contact, 200) || 'not given'), 'Version: ' + (line(b.about, 200) || 'not given'), 'Sent: ' + date].join('\n') + '\n';
    try { await save(`feedback/${date.slice(0, 19).replace(/:/g, '-')} ${b.kind}.txt`, text); } catch (e) { console.error('feedback not saved:', e && e.name); return say(502, 'It couldn’t be saved just now. Try again in a minute.'); }
    seen.set(who, [...times, t]); today++; return say(200);
  };
}
