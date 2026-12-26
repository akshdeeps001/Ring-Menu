// The number of downloads, straight from GitHub: every version, Windows and Linux. Updates that install themselves aren't counted there.
(async () => {
  const line = document.getElementById('downloads'), KEY = 'downloads'; if (!line) return;
  const show = (n) => { if (!(n > 0)) return; line.textContent = 'Downloaded ' + n.toLocaleString('en') + (n === 1 ? ' time' : ' times'); line.classList.add('known'); };
  try { const old = JSON.parse(sessionStorage.getItem(KEY)); if (old && Date.now() - old.at < 6e5) return show(old.n); } catch (e) { }
  try {
    let n = 0;
    for (let page = 1; page <= 5; page++) {
      const r = await fetch('https://api.github.com/repos/akshdeeps001/Ring-Menu/releases?per_page=100&page=' + page, { headers: { Accept: 'application/vnd.github+json' } }); if (!r.ok) return;
      const releases = await r.json(); for (const x of releases) for (const a of x.assets) n += a.download_count; if (releases.length < 100) break;
    }
    show(n); try { sessionStorage.setItem(KEY, JSON.stringify({ n, at: Date.now() })); } catch (e) { }
  } catch (e) { } // offline or blocked: the line stays empty
})();
