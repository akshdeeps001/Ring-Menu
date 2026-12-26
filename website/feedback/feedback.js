// The form. The app opens this page with #v=2.5&os=Windows%2011, which is shown and sent along; #kind=ring starts on that choice.
(() => {
  const $ = (id) => document.getElementById(id), form = $('form'), from = new URLSearchParams(location.hash.slice(1)), KEY = 'feedback';
  const asks = { problem: 'What happened, and what were you doing?', idea: 'What would you like?', ring: 'What is it good for?', other: 'What’s on your mind?' }, field = (name) => form.elements[name];
  const clean = (s) => (s || '').replace(/[^\w .()-]/g, '').slice(0, 60), v = clean(from.get('v')), os = clean(from.get('os')), about = v ? 'Ring Menu ' + v + (os ? ', ' + os : '') : '';
  if (about) { $('about').textContent = 'Sent with it: ' + about + '.'; $('about').hidden = false; }
  if (Object.hasOwn(asks, from.get('kind') || '')) field('kind').value = from.get('kind');
  const kind = () => { const k = field('kind').value; $('ringfield').hidden = k !== 'ring'; $('ask').textContent = asks[k]; tell(''); };
  function tell(text, bad) { $('state').textContent = text; for (const x of [$('ring'), $('message')]) x.removeAttribute('aria-invalid'); if (bad) { bad.setAttribute('aria-invalid', 'true'); bad.focus(); } }
  for (const r of field('kind')) r.addEventListener('change', kind);
  // What was typed survives a reload or a failed connection.
  try { const old = JSON.parse(sessionStorage.getItem(KEY)); if (old) { $('message').value = old.message || ''; $('contact').value = old.contact || ''; } } catch (e) { }
  form.addEventListener('input', () => { try { sessionStorage.setItem(KEY, JSON.stringify({ message: $('message').value, contact: $('contact').value })); } catch (e) { } });
  kind(); let busy = false;
  form.addEventListener('submit', async (e) => {
    e.preventDefault(); if (busy) return; const k = field('kind').value, ring = k === 'ring' ? $('ring').value.trim() : '', message = $('message').value.trim();
    if (k === 'ring' && !/^(https:\/\/ring-menu\.vercel\.app\/add\/#|ringmenu:)[\w-]+$/.test(ring)) return tell('Paste the link to your ring. In Ring Menu, choose Share, then Copy link.', $('ring'));
    if (k !== 'ring' && message.length < 3) return tell('Write a few words first.', $('message'));
    busy = true; tell(''); $('send').setAttribute('aria-disabled', 'true'); $('send').textContent = 'Sending';
    let error = 'It didn’t go through. Check your connection and try again; your text is still here.';
    try {
      const r = await fetch('/api/feedback', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ kind: k, message, ring, contact: $('contact').value, about, website: field('website').value }) });
      if (r.ok) error = ''; else { const j = await r.json().catch(() => null); if (j && j.error) error = j.error; }
    } catch (x) { }
    busy = false; $('send').removeAttribute('aria-disabled'); $('send').textContent = 'Send feedback'; if (error) return tell(error);
    try { sessionStorage.removeItem(KEY); } catch (x) { }
    $('after').textContent = $('contact').value.trim() ? 'You may hear back where you asked.' : 'It helps decide what gets built next.'; form.hidden = true; $('done').hidden = false; $('done').focus();
  });
  $('again').addEventListener('click', () => { $('message').value = $('ring').value = ''; form.hidden = false; $('done').hidden = true; kind(); $('message').focus(); });
})();
