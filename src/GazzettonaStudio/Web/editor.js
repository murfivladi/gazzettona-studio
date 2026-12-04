// Редактор полосы внутри WebView2: правка текста на странице, выбор блока, проверки вёрстки.
(function () {
  'use strict';
  var wv = window.chrome && window.chrome.webview;
  function post(msg) { if (wv) wv.postMessage(JSON.stringify(msg)); }

  var selected = null;
  var timers = {};

  try { document.execCommand('defaultParagraphSeparator', false, 'p'); } catch (e) { /* не критично */ }

  function blockEl(id) { return document.querySelector('.block[data-block="' + id + '"]'); }

  function select(id, notify) {
    document.querySelectorAll('.block.selected').forEach(function (b) { b.classList.remove('selected'); });
    selected = id || null;
    var el = id && blockEl(id);
    if (el) el.classList.add('selected');
    if (notify) post({ type: 'select', block: selected });
  }

  function readText(el) {
    if (el.dataset.field === 'body') {
      var parts = [];
      el.childNodes.forEach(function (n) {
        var t = (n.innerText !== undefined ? n.innerText : n.textContent) || '';
        t = t.replace(/ /g, ' ').trim();
        if (t) parts.push(t.replace(/\n+/g, ' '));
      });
      return parts.join('\n\n');
    }
    return (el.innerText || '').replace(/ /g, ' ').replace(/\s*\n\s*/g, ' ').trim();
  }

  document.addEventListener('click', function (e) {
    var b = e.target.closest('.block');
    if (b && b.dataset.block !== selected) select(b.dataset.block, true);
  });

  // Заголовки и рубрики — одна строка: Enter не вставляет перенос
  document.addEventListener('keydown', function (e) {
    var f = e.target.closest && e.target.closest('[data-field]');
    if (f && e.key === 'Enter' && f.dataset.field !== 'body') { e.preventDefault(); f.blur(); }
  });

  // Вставка только простым текстом, без чужого форматирования
  document.addEventListener('paste', function (e) {
    var f = e.target.closest && e.target.closest('[data-field]');
    if (!f) return;
    e.preventDefault();
    var text = (e.clipboardData || window.clipboardData).getData('text/plain');
    document.execCommand('insertText', false, text);
  });

  document.addEventListener('input', function (e) {
    var f = e.target.closest && e.target.closest('[data-field]');
    if (!f) return;
    var b = f.closest('.block');
    var scope = f.dataset.scope === 'issue' ? 'issue' : 'block';
    var key = (b ? b.dataset.block : 'issue') + '|' + f.dataset.field;
    clearTimeout(timers[key]);
    timers[key] = setTimeout(function () {
      post({ type: 'edit', scope: scope, block: b ? b.dataset.block : null, field: f.dataset.field, value: readText(f) });
      check();
    }, 350);
  });

  // Проверки вёрстки: переполнение и пустые блоки
  function check() {
    var items = [];
    document.querySelectorAll('.page').forEach(function (page, pi) {
      var grid = page.querySelector('.grid');
      if (!grid) return;
      var limit = grid.clientHeight;
      page.querySelectorAll('.block').forEach(function (b) {
        b.classList.remove('warn-overflow', 'warn-empty');
        var headline = b.querySelector('[data-field="headline"]');
        var body = b.querySelector('[data-field="body"]');
        var empty = (!headline || !headline.innerText.trim()) && (!body || !body.innerText.trim());
        var overflow = b.offsetTop + b.offsetHeight > limit + 1 || b.scrollHeight > b.clientHeight + 1;
        if (empty) { b.classList.add('warn-empty'); items.push({ block: b.dataset.block, page: pi, kind: 'empty' }); }
        else if (overflow) { b.classList.add('warn-overflow'); items.push({ block: b.dataset.block, page: pi, kind: 'overflow' }); }
      });
    });
    post({ type: 'warnings', items: items });
  }

  function pageRect(index) {
    var p = document.querySelectorAll('.page')[index];
    if (!p) return null;
    p.scrollIntoView({ block: 'start' });
    var r = p.getBoundingClientRect();
    return { x: r.left + window.scrollX, y: r.top + window.scrollY, width: r.width, height: r.height };
  }

  if (wv) {
    wv.addEventListener('message', function (e) {
      var m = e.data || {};
      if (m.type === 'select') { select(m.block, false); var el = m.block && blockEl(m.block); if (el && m.scroll) el.scrollIntoView({ block: 'center', behavior: 'smooth' }); }
      if (m.type === 'scrollToPage') { var p = document.querySelectorAll('.page')[m.index]; if (p) p.scrollIntoView({ block: 'start', behavior: 'smooth' }); }
      if (m.type === 'check') check();
      if (m.type === 'scrollTo') window.scrollTo(0, m.y || 0);
    });
  }

  window.gz = { pageRect: pageRect, pageCount: function () { return document.querySelectorAll('.page').length; }, check: check };

  var editable = document.body.classList.contains('editable');
  function ready() { if (editable) check(); post({ type: 'ready', pages: window.gz.pageCount(), w: window.innerWidth, h: window.innerHeight, vis: document.visibilityState }); }
  if (document.fonts && document.fonts.ready) document.fonts.ready.then(ready); else window.addEventListener('load', ready);
})();
