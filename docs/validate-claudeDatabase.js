/* Validates docs/claudeDatabase/database-data.js.
   Run from the project root:  node docs/validate-claudeDatabase.js
   Exits with code 1 and a list of problems if anything disagrees. */
'use strict';

const path = require('path');
const fs = require('fs');
const folder = path.join(__dirname, 'claudeDatabase');
const db = require(path.join(folder, 'database-data.js'));

const problems = [];
const check = (ok, message) => { if (!ok) problems.push(message); };
const duplicates = list => list.filter((item, index) => list.indexOf(item) !== index);

const tables = new Map(db.tables.map(t => [t.name, t]));
const groupIds = db.groups.map(g => g.id);
const column = (table, name) => tables.get(table)?.columns.find(c => c.name === name);
const isIdentifier = name => /^[a-z][a-z0-9_]*$/.test(name);
const baseType = type => type.replace(/\s+/g, '').toUpperCase();

// The column sets that identify one row: primary key, single unique columns, multi-column uniques.
const keysOf = t => [t.columns.filter(c => c.pk).map(c => c.name),
  ...t.columns.filter(c => c.uq).map(c => [c.name]), ...(t.uniques || [])];
const isKey = (t, columns) => keysOf(t).some(key => key.join() === columns.join());
const isAlone = (t, name) => keysOf(t).some(key => key.length === 1 && key[0] === name);

// ---------- groups and tables ----------
check(!duplicates(groupIds).length, 'Duplicate group id');
check(!duplicates(db.tables.map(t => t.name)).length, 'Duplicate table: ' + duplicates(db.tables.map(t => t.name)));
for (const g of db.groups) check(db.tables.some(t => t.group === g.id), `Group ${g.id} has no tables`);

for (const t of db.tables) {
  check(isIdentifier(t.name), `${t.name}: not a plain identifier`);
  check(groupIds.includes(t.group), `${t.name}: unknown group ${t.group}`);
  check(t.description && !t.description.includes('\n'), `${t.name}: needs a one-line description`);
  check(t.columns.some(c => c.pk), `${t.name}: no primary key`);
  check(!duplicates(t.columns.map(c => c.name)).length, `${t.name}: duplicate column`);
  const known = name => t.columns.some(c => c.name === name);
  for (const c of t.columns) {
    const at = `${t.name}.${c.name}`;
    check(isIdentifier(c.name), `${at}: not a plain identifier`);
    check(/^(INT|SMALLINT|TINYINT|BIT|DATE|TIME\(\d\)|DATETIME2\(\d\)|DATETIMEOFFSET\(\d\)|ROWVERSION|CHAR\(\d+\)|N?VARCHAR\((\d+|MAX)\)|DECIMAL\(\d+,\d+\))$/.test(c.type), `${at}: odd type ${c.type}`);
    check(!(c.pk && c.null), `${at}: primary key cannot be null`);
    if (c.name.endsWith('_id') && !c.pk && !c.polymorphic) check(c.fk, `${at}: looks like a foreign key but has no fk flag`);
    if (c.enum) {
      check(!duplicates(c.enum).length, `${at}: repeated enum value`);
      const size = Number(/\((\d+)\)/.exec(c.type)?.[1]);
      for (const value of c.enum) check(value.length <= size, `${at}: "${value}" does not fit ${c.type}`);
      if (c.default) check(c.enum.includes(c.default.replace(/'/g, '')), `${at}: default ${c.default} is not in the enum`);
    }
    // ---------- every foreign key has exactly one relationship, and the reverse ----------
    const matching = db.relationships.filter(r => r.from === t.name && r.column === c.name);
    if (c.fk) check(matching.length === 1, `${at}: fk flag but ${matching.length} relationships`);
    else check(matching.length === 0, `${at}: relationship without the fk flag`);
  }
  for (const u of t.uniques || []) check(u.every(known), `${t.name}: unique on unknown column (${u})`);
  for (const i of t.indexes || []) check(i.every(known), `${t.name}: index on unknown column (${i})`);
  for (const f of t.filtered || []) check(f.columns.every(known) && f.where && f.name, `${t.name}: bad filtered index`);
  const names = [...(t.checks || []).map(k => k.name), ...t.columns.filter(c => c.enum).map(c => c.name)];
  check(!duplicates(names).length, `${t.name}: two checks share the name ${duplicates(names)}`);
  // Quoted words inside checks and filters must be real enum values of this table.
  const allowed = new Set(t.columns.flatMap(c => c.enum || []));
  for (const rule of [...(t.checks || []).map(k => k.sql), ...(t.filtered || []).map(f => f.where)]) {
    for (const [, value] of rule.matchAll(/'([^']*)'/g)) {
      if (!/%/.test(value)) check(allowed.has(value), `${t.name}: '${value}' is in a rule but not in any enum`);
    }
    for (const word of rule.replace(/'[^']*'/g, '').match(/\b[a-z][a-z0-9_]*\b/g) || []) check(known(word), `${t.name}: rule uses unknown column ${word}`);
  }
  for (const k of t.compositeFks || []) {
    const target = tables.get(k.to);
    check(Boolean(target) && k.columns.every(known), `${t.name}: bad composite foreign key`);
    if (target) {
      check(isKey(target, k.refColumns), `${t.name}: composite key to ${k.to}(${k.refColumns}) is not unique there`);
      k.columns.forEach((name, i) => check(baseType(column(t.name, name).type) === baseType(column(k.to, k.refColumns[i]).type), `${t.name}.${name}: composite type differs`));
    }
  }
  if (t.seed) {
    const required = t.columns.filter(c => c.name !== 'id' && !c.null && !c.default).map(c => c.name);
    check(t.seed.columns.every(known), `${t.name}: seed uses an unknown column`);
    check(required.every(name => t.seed.columns.includes(name)), `${t.name}: seed misses a required column`);
    for (const row of t.seed.rows) check(row.length === t.seed.columns.length, `${t.name}: seed row has the wrong length`);
    t.seed.columns.forEach((name, i) => {
      const values = column(t.name, name).enum;
      if (values) for (const row of t.seed.rows) check(values.includes(row[i]), `${t.name}: seed value ${row[i]} not in enum`);
      const link = db.relationships.find(r => r.from === t.name && r.column === name);
      if (link) for (const row of t.seed.rows) check(row[i] >= 1 && row[i] <= tables.get(link.to).seed.rows.length, `${t.name}: seed points at missing ${link.to} ${row[i]}`);
    });
  }
}

// ---------- relationships ----------
const CARDS = ['one', 'zeroOne', 'many', 'zeroMany'];
for (const r of db.relationships) {
  const at = `${r.from}.${r.column} -> ${r.to}`;
  const from = tables.get(r.from), to = tables.get(r.to), col = column(r.from, r.column);
  check(from && to && col, `${at}: unknown table or column`);
  if (!from || !to || !col) continue;
  check(CARDS.includes(r.fromCard) && CARDS.includes(r.toCard), `${at}: unknown cardinality`);
  const key = to.columns.filter(c => c.pk);
  check(key.length === 1, `${at}: target needs a single-column primary key`);
  check(key[0] && baseType(key[0].type) === baseType(col.type), `${at}: type differs from the key it points at`);
  check((r.toCard === 'zeroOne') === col.null, `${at}: "to" side ${r.toCard} disagrees with ${col.null ? 'a nullable' : 'a required'} column`);
  check(r.fromCard.toLowerCase().includes('many') !== isAlone(from, r.column), `${at}: "from" side ${r.fromCard} disagrees with the unique flags`);
  check(r.label && r.label.length <= 16, `${at}: verb label missing or too long`);
}

// ---------- layout ----------
const placed = db.LAYOUT.flat();
for (const t of db.tables) check(placed.includes(t.name), `${t.name}: missing from LAYOUT`);
for (const name of placed) check(tables.has(name), `LAYOUT has unknown table ${name}`);
check(!duplicates(placed).length, 'LAYOUT repeats ' + duplicates(placed));

// ---------- no circular references, so CREATE order exists ----------
const visited = new Map();
(function () {
  const visit = (name, trail) => {
    if (visited.get(name) === 'done') return;
    if (visited.get(name) === 'open') return problems.push('Circular reference: ' + [...trail, name].join(' -> '));
    visited.set(name, 'open');
    const targets = [...db.relationships.filter(r => r.from === name).map(r => r.to), ...(tables.get(name)?.compositeFks || []).map(k => k.to)];
    for (const target of new Set(targets)) if (target !== name) visit(target, [...trail, name]);
    visited.set(name, 'done');
  };
  for (const t of db.tables) visit(t.name, []);
})();

// ---------- rules and status maps ----------
for (const section of db.rules) for (const item of section.items) for (const name of item.tables) check(tables.has(name), `Rule mentions unknown table ${name}`);
for (const map of db.statusMaps) {
  for (const name of map.column.split(', ')) check(column(map.table, name), `Status map ${map.title}: unknown column ${name}`);
  const stored = map.values.filter(v => !v[3]).map(v => v[0]);
  const real = column(map.table, map.column)?.enum || [];
  check(stored.slice().sort().join() === real.slice().sort().join(), `Status map ${map.title} differs from the enum of ${map.table}.${map.column}`);
}

// ---------- the folder and the "no inline code" promise ----------
const files = fs.readdirSync(folder).sort();
check(files.join() === 'database-data.js,database.css,database.html,database.js', 'Unexpected files: ' + files);
if (files.includes('database.html')) {
  const html = fs.readFileSync(path.join(folder, 'database.html'), 'utf8');
  check(!/<style\b/i.test(html), 'database.html has a <style> block');
  check(!/\sstyle\s*=/i.test(html), 'database.html has a style attribute');
  check(!/\son[a-z]+\s*=/i.test(html), 'database.html has an inline event handler');
  check(![...html.matchAll(/<script\b[^>]*>([\s\S]*?)<\/script>/gi)].some(m => m[1].trim()), 'database.html has inline script code');
  const css = fs.readFileSync(path.join(folder, 'database.css'), 'utf8');
  for (const g of groupIds) check(css.includes(`.group-${g} `), `database.css has no colour for group ${g}`);
  const js = fs.readFileSync(path.join(folder, 'database.js'), 'utf8');
  check(!/setAttribute\(\s*['"]style|style=\\?["']|\.on(click|change|input)\s*=/.test(js), 'database.js writes inline styles or handlers');
}

const totals = `${db.tables.length} tables, ${db.tables.reduce((n, t) => n + t.columns.length, 0)} columns, ${db.relationships.length} relationships`;
if (problems.length) {
  console.error(`${problems.length} problem(s) in ${totals}:\n- ` + problems.join('\n- '));
  process.exit(1);
}
console.log('OK: ' + totals);
