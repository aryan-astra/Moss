const DAY = 86_400_000;
const RETENTION_DAYS = 90;
const VERSION_LIMIT = 50;
const GROUP_LIMIT = 100;
const platforms = ['windows', 'linux', 'macos', 'android'];

// Stable Companion.Id values only. Never accept arbitrary "pet_*" strings.
const pets = `snorlax moss pip lark inky clover puck waffle maple ember boba soot skipper
  ayush pipkin bramble ducky midnight tiger lion wolf capybara persian sphynx bengal
  ragdoll munchkin shorthair bobtail fold spitz collie terrier hermit frog axolotl pug
  dachshund retriever hamster quire vesper nib tamar possum otter bao clippy dot merlin
  rocky f1`.split(/\s+/);
const intervals = ['le_16ms', 'le_33ms', 'le_100ms', 'le_500ms', 'le_2000ms', 'gt_2000ms'];
const metrics = {
  usage: new Set([
    'launch', 'active', 'studio_open', 'companion_change', 'toy_start', 'pocket_open',
    'lamp_toggle', 'home_start', 'active_seconds', 'illustrated', 'sculpted',
    'toy_yarn', 'toy_football', 'toy_bubble', 'toy_butterfly',
    ...pets.map(pet => `pet_${pet}`),
  ]),
  errors: new Set(['crash', 'handled']),
  performance: new Set([
    ...['startup', 'frame', 'studio_open'].flatMap(name => intervals.map(i => `${name}_${i}`)),
    'cpu_le_1pct', 'cpu_le_5pct', 'cpu_le_15pct', 'cpu_gt_15pct',
    'ram_le_128mb', 'ram_le_256mb', 'ram_le_512mb', 'ram_gt_512mb',
    'frame_late', 'frame_ontime',
  ]),
};
const features = new Set(['app', 'renderer', 'update', 'storage', 'lamp', 'pocket', 'audio', 'studio']);
const codes = new Set(['argument', 'state', 'io', 'access', 'timeout', 'memory', 'interop', 'unexpected']);
const fields = ['schema', 'id', 'platform', 'version', 'category', 'counts'];
const allowedFields = {
  usage: new Set([...fields, 'installation']),
  errors: new Set([...fields, 'feature', 'code', 'fingerprint']),
  performance: new Set(fields),
};

function record(value) {
  return value !== null && typeof value === 'object' && Object.getPrototypeOf(value) === Object.prototype;
}

function identifier(value) {
  return typeof value === 'string' && /^[0-9a-f]{32}$/.test(value);
}

function validBatch(batch) {
  if (!record(batch) || batch.schema !== 1 || !platforms.includes(batch.platform) || !identifier(batch.id) ||
      typeof batch.version !== 'string' || !/^\d{1,5}\.\d{1,5}\.\d{1,5}$/.test(batch.version) ||
      !batch.version.split('.').every(n => Number(n) <= 65535 && String(Number(n)) === n) ||
      typeof batch.category !== 'string' || !Object.hasOwn(metrics, batch.category) ||
      !record(batch.counts)) return false;

  const { category, counts } = batch;
  const allowed = allowedFields[category];
  if (Object.keys(batch).length !== allowed.size || !Object.keys(batch).every(k => allowed.has(k))) return false;
  if (category === 'usage' && !identifier(batch.installation)) return false;
  if (category === 'errors' && (!features.has(batch.feature) || !codes.has(batch.code) ||
      typeof batch.fingerprint !== 'string' || !/^[0-9a-f]{16}$/.test(batch.fingerprint))) return false;

  return Object.keys(counts).length > 0 && Object.entries(counts).every(([key, value]) =>
    metrics[category].has(key) && Number.isInteger(value) && value > 0 && value <= 1_000_000);
}

async function digest(value) {
  const bytes = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(value));
  return Array.from(new Uint8Array(bytes), byte => byte.toString(16).padStart(2, '0')).join('');
}

function utcDay(ms) {
  return new Date(ms).toISOString().slice(0, 10);
}

export async function ingestInsights(db, batch, nowMs = Date.now()) {
  if (!validBatch(batch)) throw new RangeError('Invalid insights batch');
  const { platform, id, version, category, counts, installation, feature = '', code = '', fingerprint = '' } = batch;
  const day = utcDay(nowMs);
  // The original (unprefixed) namespace belongs exclusively to Windows. This
  // preserves both replay protection and monthly activity across migration.
  const scope = platform === 'windows' ? '' : `${platform}:`;
  const hash = await digest(`${scope}batch:${id}`);
  const statements = [];

  // D1 runs a batch as a single transaction. Guard every write with the same
  // receipt check, then claim the receipt last. A replay cannot add a counter.
  if (category === 'usage' && counts.active) {
    const monthlyHash = await digest(`${scope}usage:${day.slice(0, 7)}:${installation}`);
    statements.push(db.prepare(`
      INSERT INTO insight_activity(platform, day, version, installation_hash)
      SELECT ?, ?, ?, ? WHERE NOT EXISTS (SELECT 1 FROM insight_receipts WHERE batch_hash = ?)
      ON CONFLICT DO NOTHING`).bind(platform, day, version, monthlyHash, hash));
  }
  statements.push(db.prepare(`
    INSERT INTO insight_totals(platform, day, version, category, metric, feature, code, fingerprint, total)
    SELECT ?, ?, ?, ?, key, ?, ?, ?, value FROM json_each(?)
    WHERE key <> 'active' AND NOT EXISTS (SELECT 1 FROM insight_receipts WHERE batch_hash = ?)
    ON CONFLICT DO UPDATE SET total = total + excluded.total`)
    .bind(platform, day, version, category, feature, code, fingerprint, JSON.stringify(counts), hash));
  statements.push(db.prepare(`
    INSERT INTO insight_receipts(batch_hash, day) VALUES (?, ?)
    ON CONFLICT DO NOTHING`).bind(hash, day));
  const results = await db.batch(statements);
  return { accepted: results.at(-1).meta.changes };
}

export async function pruneInsights(db, nowMs = Date.now()) {
  const cutoff = utcDay(nowMs - (RETENTION_DAYS - 1) * DAY);
  // Seek the expired prefix of each platform's primary key, even when all
  // records are current. Receipts have a separate day index.
  const expired = `platform IN (${platforms.map(() => '?').join(', ')}) AND day < ?`;
  await db.batch([
    db.prepare(`DELETE FROM insight_activity WHERE ${expired}`).bind(...platforms, cutoff),
    db.prepare(`DELETE FROM insight_totals WHERE ${expired}`).bind(...platforms, cutoff),
    db.prepare('DELETE FROM insight_receipts WHERE day < ?').bind(cutoff),
  ]);
}

function counters() {
  return { usage: {}, errors: {}, performance: {} };
}

// Called only from the private service binding. Separate consents mean that
// crashes, performance samples and launches cannot form a common denominator.
export async function readInsights(db, days = 30, nowMs = Date.now(), platform = 'windows') {
  if (!Number.isInteger(days) || days < 1 || days > RETENTION_DAYS) {
    throw new RangeError('Invalid insights window');
  }
  const from = utcDay(nowMs - (days - 1) * DAY);
  const through = utcDay(nowMs);
  return summarize(db, platform, from, through, days, false);
}

// Allow completed-day comparisons without snapshot subtraction or access to
// data past the retention window, even if cleanup hasn't run since midnight.
export async function readInsightsRange(db, input, nowMs = Date.now()) {
  const validDate = date => typeof date === 'string' && /^\d{4}-\d{2}-\d{2}$/.test(date) &&
    Number.isFinite(Date.parse(date)) && utcDay(Date.parse(date)) === date;
  if (!record(input) || Object.keys(input).some(key => !['from', 'through', 'platform'].includes(key)) ||
      !validDate(input.from) || !validDate(input.through) || input.through < input.from ||
      input.from < utcDay(nowMs - (RETENTION_DAYS - 1) * DAY) || input.through > utcDay(nowMs))
    throw new RangeError('Invalid UTC date range');
  const days = (Date.parse(input.through) - Date.parse(input.from)) / DAY + 1;
  const platform = Object.hasOwn(input, 'platform') ? input.platform : 'windows';
  return summarize(db, platform, input.from, input.through, days, true);
}

async function summarize(db, platform, from, through, days, series) {
  if (!platforms.includes(platform)) throw new RangeError('Invalid insights platform');
  const filter = 'platform = ?1 AND day BETWEEN ?2 AND ?3';
  const query = sql => db.prepare(sql).bind(platform, from, through);
  const [totals, daily, monthly, versions, groups] = await db.batch([
    query(series
      ? `SELECT day, category, metric, SUM(total) AS total FROM insight_totals
         WHERE ${filter} GROUP BY day, category, metric ORDER BY day`
      : `SELECT category, metric, SUM(total) AS total FROM insight_totals
         WHERE ${filter} GROUP BY category, metric`),
    query(`SELECT day, COUNT(DISTINCT installation_hash) AS activeInstallations
           FROM insight_activity WHERE ${filter} GROUP BY day ORDER BY day`),
    // A return is activity on two or more distinct days inside both the
    // requested window and one UTC month. An upgrade never counts as a return.
    query(`WITH activity AS (
             SELECT substr(day, 1, 7) AS month, COUNT(DISTINCT day) AS active_days
             FROM insight_activity WHERE ${filter}
             GROUP BY month, installation_hash
           )
           SELECT month, COUNT(*) AS activeInstallations,
                  SUM(active_days >= 2) AS returningInstallations
           FROM activity GROUP BY month ORDER BY month`),
    query(`WITH split AS (
             SELECT version, category, metric, SUM(total) AS total, MAX(day) AS last_day
             FROM insight_totals WHERE ${filter}
             GROUP BY version, category, metric
             UNION ALL
             SELECT version, 'activeByMonth', substr(day, 1, 7),
                    COUNT(DISTINCT installation_hash), MAX(day)
             FROM insight_activity WHERE ${filter}
             GROUP BY version, substr(day, 1, 7)
           ), recent AS (
             SELECT version, MAX(last_day) AS seen FROM split GROUP BY version
             ORDER BY seen DESC, version LIMIT ${VERSION_LIMIT + 1}
           )
           SELECT version, category, metric, total FROM split JOIN recent USING (version)
           ORDER BY seen DESC, version, category, metric`),
    query(`SELECT version, feature, code, fingerprint,
                  SUM(CASE WHEN metric = 'crash' THEN total ELSE 0 END) AS crash,
                  SUM(CASE WHEN metric = 'handled' THEN total ELSE 0 END) AS handled
           FROM insight_totals WHERE ${filter} AND category = 'errors'
           GROUP BY version, feature, code, fingerprint
           ORDER BY SUM(total) DESC, version, feature, code, fingerprint
           LIMIT ${GROUP_LIMIT + 1}`),
  ]);

  const summary = counters();
  const byDay = new Map();
  for (const { day, category, metric, total } of totals.results) {
    summary[category][metric] = (summary[category][metric] ?? 0) + total;
    if (series) {
      if (!byDay.has(day)) byDay.set(day, { day, ...counters() });
      byDay.get(day)[category][metric] = total;
    }
  }
  const byVersion = new Map();
  for (const { version, category, metric, total } of versions.results) {
    if (!byVersion.has(version)) byVersion.set(version, { version, activeByMonth: {}, ...counters() });
    byVersion.get(version)[category][metric] = total;
  }
  return {
    platform, from, through, days, ...summary,
    daily: daily.results,
    ...(series ? { dailyMetrics: Array.from(byDay.values()) } : {}),
    monthly: monthly.results,
    versions: Array.from(byVersion.values()).slice(0, VERSION_LIMIT),
    errorGroups: groups.results.slice(0, GROUP_LIMIT),
    truncated: { versions: byVersion.size > VERSION_LIMIT, errorGroups: groups.results.length > GROUP_LIMIT },
  };
}
