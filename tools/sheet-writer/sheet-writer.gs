const TOKEN = '__FORZA_PADDOCK_TOKEN__';

/**
 * Forza Paddock sheet writer: a Google Apps Script web app (ADR-0033).
 *
 * The owner's edition of the Forza Paddock Windows app reads a tune from his
 * screen and POSTs it here; this script writes it into the matching
 * "<class> <PI> - <surface>" tab of the "Forza Paddock Tune Recommendations"
 * spreadsheet, as the owner would by hand.
 *
 * Setup (done once, by the owner):
 *   1. Open the spreadsheet, Extensions > Apps Script, and replace the whole
 *      editor content with this file as the app copied it (the app has already
 *      put the owner's secret in TOKEN above; never commit a real token).
 *   2. Deploy > New deployment > Web app, Execute as: Me, Who has access:
 *      Anyone. Give the /exec URL to the app.
 *   Dates are made at midnight in the spreadsheet's own time zone, so the
 *   script's time zone does not matter.
 *
 * Security: "Anyone" means anyone holding the URL can call it, so every request
 * must carry the token; a request without the right token changes nothing.
 * The script never creates, renames or deletes tabs, never touches the rows
 * above the header, never writes Difficulty (the owner's own review) and, in a
 * row that already exists, only fills cells that are still empty. Text read
 * from the game is always written as text, never as a formula. A new row goes
 * only into a row whose cells are all empty (Difficulty included), and never
 * when the tune's code is already in another surface tab of its class (the
 * owner moved it there or kept only one of a Dirt + CC pair).
 *
 * Request (POST body, JSON):
 *   { "token": "...", "test": true }   -> { ok: true, tabs: <class tabs> }
 *   { "token": "...", "rows": [Row] }  -> { ok: true, results: [Result] }
 * Row: { tab, manufacturer, model, tuner, tuneName, drivetrain?, power?,
 *        weight?, suspension?, tyres?, date? (yyyy-mm-dd), code }
 * Result: { code, tab, ok, action?: added|updated|unchanged|elsewhere, row?,
 *          where? (the other tab, for elsewhere), error? }
 * Errors: not-configured, bad-request, token, busy (whole request);
 *         tab, no-tab, header, code, missing, too-many, write (per row).
 */

// Built from two pieces so that the app replacing the placeholder in TOKEN
// does not replace this copy too (which would refuse every request).
const TOKEN_PLACEHOLDER_ = '__FORZA_PADDOCK_' + 'TOKEN__';

const TAB_PATTERN_ = /^(D|C|B|A|S1|S2|R|X) \d{3} - (Road|Dirt|CC)$/;
const MAX_ROWS_PER_REQUEST_ = 25;
const MAX_TEXT_ = 200;
const HEADER_SEARCH_ROWS_ = 10;
const LOCK_WAIT_MS_ = 20000;

// Request field -> sheet header. Difficulty is absent on purpose: only the
// owner fills it, and a row without it stays off the site (ADR-0033, 6A).
const FIELDS_ = [
  ['manufacturer', 'Manufacturer'],
  ['model', 'Model/Car'],
  ['tuner', 'Tuner'],
  ['tuneName', 'Tune Name'],
  ['drivetrain', 'Drivetrain'],
  ['power', 'Power'],
  ['weight', 'Weight'],
  ['suspension', 'Suspension'],
  ['tyres', 'Tyre Compound'],
  ['date', 'Date Created'],
  ['code', 'Sharecode'],
];
const REQUIRED_ = ['manufacturer', 'model', 'tuner', 'tuneName'];
// Read only, never written: a row with a Difficulty is the owner's, never free.
const DIFFICULTY_ = 'Difficulty';
const SURFACES_ = ['Road', 'Dirt', 'CC'];

/** Opening the URL in a browser only confirms the deployment; no data. */
function doGet() {
  return reply_({ ok: true });
}

function doPost(e) {
  if (typeof TOKEN !== 'string' || TOKEN.trim() === '' || TOKEN === TOKEN_PLACEHOLDER_) {
    return reply_({ ok: false, error: 'not-configured' });
  }
  const body = parseBody_(e);
  if (!body) return reply_({ ok: false, error: 'bad-request' });
  if (typeof body.token !== 'string' || body.token !== TOKEN) {
    return reply_({ ok: false, error: 'token' });
  }

  const book = SpreadsheetApp.getActive();
  if (body.test === true) {
    const tabs = book.getSheets().filter(function (sheet) {
      return TAB_PATTERN_.test(sheet.getName());
    }).length;
    return reply_({ ok: true, tabs: tabs });
  }
  if (!Array.isArray(body.rows)) return reply_({ ok: false, error: 'bad-request' });

  // One writer at a time, so two requests never pick the same empty row.
  const lock = LockService.getDocumentLock();
  try {
    lock.waitLock(LOCK_WAIT_MS_);
  } catch (err) {
    return reply_({ ok: false, error: 'busy' });
  }
  try {
    return reply_({ ok: true, results: writeRows_(book, body.rows) });
  } finally {
    lock.releaseLock();
  }
}

function reply_(x) {
  return ContentService.createTextOutput(JSON.stringify(x)).setMimeType(
    ContentService.MimeType.JSON,
  );
}

function parseBody_(e) {
  const text =
    e && e.postData && typeof e.postData.contents === 'string' ? e.postData.contents : '';
  let body;
  try {
    body = JSON.parse(text);
  } catch (err) {
    return null;
  }
  return isObject_(body) ? body : null;
}

function isObject_(x) {
  return x !== null && typeof x === 'object' && !Array.isArray(x);
}

function writeRows_(book, rows) {
  // views: tab name -> its cells, read once per request (null: no such tab).
  // added: "tab|digits" of the rows this request added, so the second tab of a
  // Dirt + CC pair is not taken for a copy the owner kept elsewhere.
  const state = { views: {}, added: {} };
  return rows.map(function (raw, i) {
    const row = isObject_(raw) ? raw : {};
    const result = {
      code: typeof row.code === 'string' ? row.code : '',
      tab: typeof row.tab === 'string' ? row.tab : '',
    };
    if (i >= MAX_ROWS_PER_REQUEST_) return Object.assign(result, { ok: false, error: 'too-many' });
    try {
      return Object.assign(result, writeRow_(book, state, row));
    } catch (err) {
      // A failed write may leave the cached view stale: read the tab again next time.
      delete state.views[result.tab];
      return Object.assign(result, { ok: false, error: 'write' });
    }
  });
}

function writeRow_(book, state, row) {
  if (typeof row.tab !== 'string' || !TAB_PATTERN_.test(row.tab)) {
    return { ok: false, error: 'tab' };
  }
  const digits = typeof row.code === 'string' ? row.code.replace(/\D/g, '') : '';
  if (digits.length !== 9) return { ok: false, error: 'code' };

  const values = {};
  FIELDS_.forEach(function (pair) {
    const field = pair[0];
    if (field === 'code') {
      values.code = digits.slice(0, 3) + ' ' + digits.slice(3, 6) + ' ' + digits.slice(6);
    } else if (field === 'date') {
      const date = parseIsoDate_(row.date, timeZone_(book));
      if (date) values.date = date; // an unreadable date is skipped, the row still goes in
    } else {
      const text = cleanText_(row[field]);
      if (text) values[field] = text;
    }
  });
  for (let i = 0; i < REQUIRED_.length; i++) {
    if (!values[REQUIRED_[i]]) return { ok: false, error: 'missing' };
  }

  const view = viewOf_(book, state, row.tab);
  if (!view) return { ok: false, error: 'no-tab' };
  if (!view.headerRow) return { ok: false, error: 'header' };

  let target = findByCode_(view, digits);
  const isNew = target === 0;
  if (isNew) {
    const other = findElsewhere_(book, state, row.tab, digits);
    if (other) return { ok: true, action: 'elsewhere', row: other.row, where: other.tab };
    target = findFreeRow_(view);
    // Marked before writing: a pair's other tab must not take a half-written
    // row of this request for the owner's copy.
    state.added[row.tab + '|' + digits] = true;
  }
  if (target === 0) {
    const last = view.grid.length;
    view.sheet.insertRowsAfter(last, 1);
    view.grid.push(emptyRow_(view.width));
    target = last + 1;
  }

  // Never overwrite: the owner may have corrected any of these by hand. The
  // code goes first: if a later cell fails, the retry finds this row by it
  // instead of starting another one.
  let wrote = 0;
  const order = [['code']].concat(
    FIELDS_.filter(function (pair) {
      return pair[0] !== 'code';
    }),
  );
  order.forEach(function (pair) {
    const field = pair[0];
    const col = view.cols[field];
    if (!col || values[field] === undefined) return;
    if (cellText_(view, target, field) !== '') return;
    const value = values[field];
    view.sheet.getRange(target, col).setValue(value instanceof Date ? value : asText_(value));
    view.grid[target - 1][col - 1] = value instanceof Date ? 'date' : value;
    wrote++;
  });

  const action = isNew ? 'added' : wrote > 0 ? 'updated' : 'unchanged';
  return { ok: true, action: action, row: target };
}

/** The tab's cells, read once per request; null when there is no such tab. */
function viewOf_(book, state, tab) {
  if (!(tab in state.views)) {
    const sheet = book.getSheetByName(tab);
    state.views[tab] = sheet ? readTab_(sheet) : null;
  }
  return state.views[tab];
}

/**
 * The code in another surface tab of the same class ("A 700 - Dirt" for
 * "A 700 - Road"), unless this request put it there; null when it is in none.
 */
function findElsewhere_(book, state, tab, digits) {
  const m = TAB_PATTERN_.exec(tab);
  const prefix = tab.slice(0, tab.length - m[2].length);
  for (let i = 0; i < SURFACES_.length; i++) {
    if (SURFACES_[i] === m[2]) continue;
    const other = prefix + SURFACES_[i];
    if (state.added[other + '|' + digits]) continue;
    const view = viewOf_(book, state, other);
    if (!view || !view.headerRow) continue;
    const row = findByCode_(view, digits);
    if (row) return { tab: other, row: row };
  }
  return null;
}

function readTab_(sheet) {
  const height = Math.max(1, sheet.getMaxRows());
  const width = Math.max(1, sheet.getMaxColumns());
  const grid = sheet.getRange(1, 1, height, width).getDisplayValues();
  const view = { sheet: sheet, grid: grid, width: width, headerRow: 0, cols: {} };
  const limit = Math.min(HEADER_SEARCH_ROWS_, grid.length);
  for (let r = 0; r < limit; r++) {
    const names = grid[r].map(headerKey_);
    if (names.indexOf('tune name') < 0 || names.indexOf('sharecode') < 0) continue;
    view.headerRow = r + 1;
    FIELDS_.forEach(function (pair) {
      const c = names.indexOf(headerKey_(pair[1]));
      if (c >= 0) view.cols[pair[0]] = c + 1;
    });
    const d = names.indexOf(headerKey_(DIFFICULTY_));
    if (d >= 0) view.difficultyCol = d + 1;
    break;
  }
  return view;
}

function findByCode_(view, digits) {
  for (let r = view.headerRow + 1; r <= view.grid.length; r++) {
    if (cellText_(view, r, 'code').replace(/\D/g, '') === digits) return r;
  }
  return 0;
}

/** The first data row whose cells the script knows, Difficulty included, are all empty. */
function findFreeRow_(view) {
  for (let r = view.headerRow + 1; r <= view.grid.length; r++) {
    const free = FIELDS_.every(function (pair) {
      return cellText_(view, r, pair[0]) === '';
    });
    const line = view.grid[r - 1];
    const difficulty =
      view.difficultyCol && line ? String(line[view.difficultyCol - 1]).trim() : '';
    if (free && difficulty === '') return r;
  }
  return 0;
}

/** Trimmed display text of a mapped cell; '' when the column is not in the sheet. */
function cellText_(view, row, field) {
  const col = view.cols[field];
  if (!col) return '';
  const line = view.grid[row - 1];
  return line && line[col - 1] !== undefined ? String(line[col - 1]).trim() : '';
}

function emptyRow_(width) {
  const line = [];
  for (let c = 0; c < width; c++) line.push('');
  return line;
}

function headerKey_(text) {
  return String(text).trim().replace(/\s+/g, ' ').toLowerCase();
}

/** One line of plain text: control characters and runs of spaces become one space. */
function cleanText_(value) {
  if (typeof value !== 'string') return '';
  return value
    .replace(/[\u0000-\u001f\u007f\s]+/g, ' ')
    .trim()
    .slice(0, MAX_TEXT_)
    .trim();
}

/**
 * Sheets reads a written string like typed input: "=..." becomes a formula and
 * "445 475 404" or "1/2" may become a number or a date. A leading apostrophe
 * keeps the exact text (Sheets does not show the apostrophe).
 */
function asText_(text) {
  return /^[=+\-@']/.test(text) || !/\p{L}/u.test(text) ? "'" + text : text;
}

/** The spreadsheet's time zone ("America/Sao_Paulo"), or null outside Apps Script. */
function timeZone_(book) {
  return book && typeof book.getSpreadsheetTimeZone === 'function'
    ? book.getSpreadsheetTimeZone()
    : null;
}

/**
 * Strict yyyy-mm-dd; a real Date so the sheet shows it in its own format. In
 * Apps Script it is midnight in the spreadsheet's time zone (a Date made in the
 * script's own zone could show the day before or after).
 */
function parseIsoDate_(value, timeZone) {
  if (typeof value !== 'string') return null;
  const m = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value.trim());
  if (!m) return null;
  const y = Number(m[1]);
  const month = Number(m[2]);
  const d = Number(m[3]);
  const date = new Date(y, month - 1, d);
  const same = date.getFullYear() === y && date.getMonth() === month - 1 && date.getDate() === d;
  if (!same) return null;
  if (timeZone && typeof Utilities !== 'undefined') {
    return Utilities.parseDate(m[1] + '-' + m[2] + '-' + m[3], timeZone, 'yyyy-MM-dd');
  }
  return date;
}
