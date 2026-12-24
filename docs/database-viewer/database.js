/* Draws every view of the database from database-data.js. No framework, no inline code. */
(function () {
  'use strict';

  var inBrowser = typeof document !== 'undefined';
  var DB = inBrowser ? window.DATABASE : require('./database-data.js');
  var byName = {};
  DB.tables.forEach(function (t) { byName[t.name] = t; });

  function pkOf(table) { return table.columns.filter(function (c) { return c.pk; }).map(function (c) { return c.name; }); }
  function plural(n, word) { return n + ' ' + word + (n === 1 ? '' : 's'); }

  /* ==================== SQL ==================== */

  // Each table after the ones it references, keeping the written order where possible.
  function creationOrder() {
    var done = {}, order = [];
    function visit(t) {
      if (done[t.name]) return;
      done[t.name] = true;
      DB.relationships.forEach(function (r) { if (r.from === t.name) visit(byName[r.to]); });
      (t.compositeFks || []).forEach(function (k) { visit(byName[k.to]); });
      order.push(t);
    }
    DB.tables.forEach(visit);
    return order;
  }

  function sqlValue(value) {
    if (value === null) return 'NULL';
    if (typeof value === 'number') return String(value);
    return "N'" + String(value).replace(/'/g, "''") + "'";
  }

  function tableSql(t) {
    var parts = t.columns.map(function (c) {
      var line = c.name + ' ' + c.type;
      // Only a column named id numbers itself. Other single-column keys borrow their value from a parent.
      if (c.pk && c.name === 'id') line += ' IDENTITY(1,1)';
      line += c.null ? ' NULL' : ' NOT NULL';
      if (c.default) line += ' CONSTRAINT DF_' + t.name + '_' + c.name + ' DEFAULT ' + c.default;
      return line;
    });
    parts.push('CONSTRAINT PK_' + t.name + ' PRIMARY KEY (' + pkOf(t).join(', ') + ')');
    t.columns.forEach(function (c) {
      if (c.uq && !c.null) parts.push('CONSTRAINT UQ_' + t.name + '_' + c.name + ' UNIQUE (' + c.name + ')');
    });
    (t.uniques || []).forEach(function (u) {
      parts.push('CONSTRAINT UQ_' + t.name + '_' + u.join('_') + ' UNIQUE (' + u.join(', ') + ')');
    });
    DB.relationships.forEach(function (r) {
      if (r.from !== t.name) return;
      parts.push('CONSTRAINT FK_' + t.name + '_' + r.column + ' FOREIGN KEY (' + r.column + ') REFERENCES ' + r.to +
        ' (' + pkOf(byName[r.to])[0] + ')' + (r.onDelete ? ' ON DELETE ' + r.onDelete : ''));
    });
    (t.compositeFks || []).forEach(function (k) {
      parts.push('CONSTRAINT FK_' + t.name + '_' + k.columns.join('_') + ' FOREIGN KEY (' + k.columns.join(', ') +
        ') REFERENCES ' + k.to + ' (' + k.refColumns.join(', ') + ')');
    });
    t.columns.forEach(function (c) {
      if (!c.enum) return;
      parts.push('CONSTRAINT CK_' + t.name + '_' + c.name + ' CHECK (' + c.name + ' IN (' +
        c.enum.map(function (v) { return "'" + v + "'"; }).join(', ') + '))');
    });
    (t.checks || []).forEach(function (k) { parts.push('CONSTRAINT CK_' + t.name + '_' + k.name + ' CHECK (' + k.sql + ')'); });
    return '-- ' + t.description + '\nCREATE TABLE ' + t.name + ' (\n    ' + parts.join(',\n    ') + '\n);\nGO\n';
  }

  function indexSql(t) {
    var lines = [];
    // SQL Server lets a plain UNIQUE hold only one NULL, so optional columns get a filtered index.
    t.columns.forEach(function (c) {
      if (c.uq && c.null) lines.push('CREATE UNIQUE INDEX UX_' + t.name + '_' + c.name + ' ON ' + t.name + ' (' + c.name + ') WHERE ' + c.name + ' IS NOT NULL;');
    });
    (t.filtered || []).forEach(function (f) {
      lines.push('CREATE UNIQUE INDEX UX_' + t.name + '_' + f.name + ' ON ' + t.name + ' (' + f.columns.join(', ') + ') WHERE ' + f.where + ';');
    });
    // EF Core indexes every foreign key that no other full index already starts with.
    var covered = [pkOf(t)].concat(t.uniques || [], t.indexes || [], t.columns.filter(function (c) { return c.uq && !c.null; }).map(function (c) { return [c.name]; }));
    var foreignKeys = DB.relationships.filter(function (r) { return r.from === t.name; }).map(function (r) { return [r.column]; })
      .concat((t.compositeFks || []).map(function (k) { return k.columns; })).sort(function (a, b) { return b.length - a.length; });
    foreignKeys.forEach(function (k) {
      var single = k.length === 1 && t.columns.some(function (c) { return c.name === k[0] && c.uq && c.null; });
      var has = covered.some(function (list) { return k.every(function (name, i) { return list[i] === name; }); });
      if (single || has) return;
      covered.push(k);
      lines.push('CREATE INDEX IX_' + t.name + '_' + k.join('_') + ' ON ' + t.name + ' (' + k.join(', ') + ');');
    });
    (t.indexes || []).forEach(function (i) {
      lines.push('CREATE INDEX IX_' + t.name + '_' + i.join('_') + ' ON ' + t.name + ' (' + i.join(', ') + ');');
    });
    return lines;
  }

  function seedSql(t) {
    var numbered = t.columns.some(function (c) { return c.name === 'id'; });
    var columns = (numbered ? ['id'] : []).concat(t.seed.columns);
    var rows = t.seed.rows.map(function (row, i) {
      return '    (' + (numbered ? [i + 1] : []).concat(row).map(sqlValue).join(', ') + ')';
    });
    var insert = 'INSERT INTO ' + t.name + ' (' + columns.join(', ') + ') VALUES\n' + rows.join(',\n') + ';\n';
    return numbered ? 'SET IDENTITY_INSERT ' + t.name + ' ON;\n' + insert + 'SET IDENTITY_INSERT ' + t.name + ' OFF;\n' : insert;
  }

  function buildSql() {
    var order = creationOrder();
    var head = '-- ' + DB.name + ' database, ' + DB.dialect + '\n-- ' + plural(DB.tables.length, 'table') + '. Run once in an empty database.\n' +
      'SET ANSI_NULLS ON;\nSET QUOTED_IDENTIFIER ON;\nGO\n\n';
    var indexes = [].concat.apply([], order.map(indexSql)).join('\n');
    var seeds = order.filter(function (t) { return t.seed; }).map(seedSql).join('\n');
    return head + order.map(tableSql).join('\n') + '\n-- Indexes\n' + indexes + '\nGO\n\n' +
      '-- System reference data. Every other table starts empty.\n' + seeds + 'GO\n';
  }

  if (!inBrowser) { module.exports = { buildSql: buildSql, creationOrder: creationOrder }; return; }

  /* ==================== Small DOM helpers ==================== */

  function add(node, attributes, children) {
    Object.keys(attributes || {}).forEach(function (key) {
      if (attributes[key] !== null && attributes[key] !== undefined) node.setAttribute(key, attributes[key]);
    });
    children.forEach(function (child) { if (child !== null && child !== undefined) node.append(child); });
    return node;
  }
  function el(tag, attributes) { return add(document.createElement(tag), attributes, [].slice.call(arguments, 2)); }
  function svg(tag, attributes) { return add(document.createElementNS('http://www.w3.org/2000/svg', tag), attributes, [].slice.call(arguments, 2)); }
  function $(selector, root) { return (root || document).querySelector(selector); }

  // Canvas measuring works even while a tab or the whole window is hidden, unlike getBBox.
  var pen = document.createElement('canvas').getContext('2d');
  var family = getComputedStyle(document.documentElement).getPropertyValue('--font').trim() || 'sans-serif';
  function textWidth(text, size, weight) {
    pen.font = (weight || 400) + ' ' + size + 'px ' + family;
    return Math.ceil(pen.measureText(text).width);
  }

  /* ==================== Diagrams ==================== */

  // The table most lines point at. Hiding its lines is what keeps the diagrams readable.
  var incoming = {};
  DB.relationships.forEach(function (r) { incoming[r.to] = (incoming[r.to] || 0) + 1; });
  var HUB = Object.keys(incoming).sort(function (a, b) { return incoming[b] - incoming[a]; })[0];

  var PAD = 50;
  var SPACE = { er: { gutter: 136, gap: 40 }, schema: { gutter: 150, gap: 26 } };
  var ROW = 21, HEAD = 28, CHIP = 25;
  var diagrams = {};

  // The most line ends on one side of a table, so a busy ER box can be tall enough to keep them apart.
  var layoutColumn = {}, sideEnds = {}, busiestSide = {};
  DB.LAYOUT.forEach(function (names, i) { names.forEach(function (name) { layoutColumn[name] = i; }); });
  DB.relationships.forEach(function (r) {
    var gap = layoutColumn[r.to] - layoutColumn[r.from];
    // Links to the hub start out hidden, so only the hub itself makes room for them, more tightly.
    (r.to === HUB ? [[r.to, gap <= 0]] : [[r.from, gap >= 0], [r.to, gap <= 0]]).forEach(function (end) {
      var key = end.join();
      sideEnds[key] = (sideEnds[key] || 0) + (r.to === HUB ? 0.5 : 1);
      busiestSide[end[0]] = Math.max(busiestSide[end[0]] || 0, sideEnds[key]);
    });
  });

  function chipsOf(column) { return ['pk', 'fk', 'uq'].filter(function (flag) { return column[flag]; }); }
  function typeText(column) { return column.type.toLowerCase() + (column.null ? ' null' : ''); }

  function boxSize(t, kind) {
    if (kind === 'er') {
      var sub = plural(t.columns.length, 'column') + ' · PK ' + pkOf(t).join(' + ');
      return { w: Math.max(textWidth(t.name, 13, 600), textWidth(sub, 11)) + 24, h: Math.max(52, 12 + 13 * (busiestSide[t.name] || 0)), sub: sub };
    }
    var chips = Math.max.apply(null, t.columns.map(function (c) { return chipsOf(c).length; })) * CHIP;
    // Each row needs its own name and type to fit side by side, with a clear gap.
    var rows = Math.max.apply(null, t.columns.map(function (c) { return textWidth(c.name, 12, 600) + 20 + textWidth(typeText(c), 11); }));
    return { w: Math.max(textWidth(t.name, 13, 600) + 24, 14 + chips + rows + 10), h: HEAD + t.columns.length * ROW + 5, chips: chips };
  }

  function layOut(kind) {
    var boxes = {}, x = PAD, tallest = 0, GUTTER = SPACE[kind].gutter, GAP = SPACE[kind].gap;
    var columns = DB.LAYOUT.map(function (names) {
      var list = names.map(function (name) { return Object.assign({ table: byName[name] }, boxSize(byName[name], kind)); });
      var width = Math.max.apply(null, list.map(function (b) { return b.w; }));
      var height = list.reduce(function (sum, b) { return sum + b.h + GAP; }, -GAP);
      tallest = Math.max(tallest, height);
      return { list: list, width: width, height: height };
    });
    columns.forEach(function (column, index) {
      // Share the spare height between the boxes, so short columns use the whole drawing.
      var gap = GAP + Math.min((tallest - column.height) / column.list.length, 90);
      var used = column.list.reduce(function (sum, b) { return sum + b.h + gap; }, -gap);
      var y = PAD + (tallest - used) / 2;
      column.list.forEach(function (b) {
        b.x = x; b.y = y; b.w = column.width; b.column = index;
        boxes[b.table.name] = b;
        y += b.h + gap;
      });
      x += column.width + GUTTER;
    });
    return { boxes: boxes, width: x - GUTTER + PAD + 80, height: tallest + PAD * 2 };
  }

  // Line endings, drawn outward (dir is +1 or -1) from a point on a box's side.
  function endShape(card, x, y, dir) {
    var at = function (d) { return x + d * dir; };
    var bar = function (d) { return 'M' + at(d) + ' ' + (y - 5) + 'V' + (y + 5); };
    if (card === 'one') return { path: bar(6) + bar(10) };
    if (card === 'zeroOne') return { path: bar(6), circle: at(14) };
    var feet = 'M' + at(0) + ' ' + (y - 6) + 'L' + at(12) + ' ' + y + 'L' + at(0) + ' ' + (y + 6);
    return card === 'many' ? { path: feet + bar(15) } : { path: feet, circle: at(16) };
  }

  function bezier(p, t) {
    var u = 1 - t, a = u * u * u, b = 3 * u * u * t, c = 3 * u * t * t, d = t * t * t;
    return { x: a * p[0] + b * p[2] + c * p[4] + d * p[6], y: a * p[1] + b * p[3] + c * p[5] + d * p[7] };
  }

  function overlaps(a, b) { return a.x < b.x + b.w && a.x + a.w > b.x && a.y < b.y + b.h && a.y + a.h > b.y; }

  // Schema ends aim at one row, ER ends use the whole side.
  function bandOf(box, kind, columnName) {
    if (kind === 'er') return { key: 'side', top: box.y + 6, height: box.h - 12 };
    var index = box.table.columns.findIndex(function (c) { return c.name === columnName; });
    return { key: columnName, top: box.y + HEAD + index * ROW + 2, height: ROW - 4 };
  }

  function drawBox(box, kind) {
    var t = box.table;
    var g = svg('g', {
      'class': 'node group-' + t.group, transform: 'translate(' + box.x + ' ' + box.y + ')', tabindex: '0', role: 'button',
      'aria-label': t.name + ', ' + plural(t.columns.length, 'column') + '. ' + t.description, 'aria-pressed': 'false', 'data-table': t.name
    });
    var headHeight = kind === 'er' ? 26 : HEAD;
    g.append(
      svg('rect', { 'class': 'box', width: box.w, height: box.h, rx: 8 }),
      svg('path', { 'class': 'head', d: 'M0 ' + headHeight + 'V8a8 8 0 0 1 8 -8H' + (box.w - 8) + 'a8 8 0 0 1 8 8V' + headHeight + 'Z' }),
      svg('text', { 'class': 'title', x: 12, y: headHeight / 2 + 4.5 }, t.name)
    );
    if (kind === 'er') {
      g.append(svg('text', { 'class': 'sub', x: 12, y: 43 }, box.sub));
    } else {
      t.columns.forEach(function (column, i) {
        var y = HEAD + i * ROW;
        if (i % 2) g.append(svg('rect', { 'class': 'stripe', x: 1, y: y, width: box.w - 2, height: ROW }));
        chipsOf(column).forEach(function (flag, n) {
          g.append(svg('g', { 'class': 'chip ' + flag, transform: 'translate(' + (8 + n * CHIP) + ' ' + (y + 4) + ')' },
            svg('rect', { width: 22, height: 13, rx: 3 }),
            svg('text', { x: 11, y: 10 }, flag.toUpperCase())));
        });
        g.append(
          svg('text', { 'class': 'name' + (column.pk ? ' key' : ''), x: 14 + box.chips, y: y + 15 }, column.name),
          svg('text', { 'class': 'type', x: box.w - 10, y: y + 15 }, typeText(column))
        );
      });
    }
    g.append(svg('rect', { 'class': 'edge', width: box.w, height: box.h, rx: 8 }));
    return g;
  }

  function relationText(list, side, withVerb) {
    return list.map(function (r) { return r[side] + (withVerb ? ' (' + r.label + ')' : ''); })
      .filter(function (text, i, all) { return all.indexOf(text) === i; }).join(', ') || 'nothing';
  }

  function createDiagram(panel) {
    var kind = panel.dataset.diagram;
    panel.append($('#diagramTemplate').content.cloneNode(true));
    var canvas = $('[data-canvas]', panel), info = $('[data-info]', panel);
    var hubBox = $('[data-hub]', panel), nameBox = $('[data-names]', panel);
    var plan = layOut(kind), scale = 1, zoomedByHand = false, pinned = null;
    var boxList = Object.keys(plan.boxes).map(function (name) { return plan.boxes[name]; });

    var root = svg('svg', {
      viewBox: '0 0 ' + plan.width + ' ' + plan.height, role: 'group',
      'aria-label': (kind === 'er' ? 'Entity relationship diagram' : 'Schema diagram') + '. Select a table to see its relationships.'
    });
    var lineLayer = svg('g'), boxLayer = svg('g'), verbLayer = svg('g');
    root.append(lineLayer, boxLayer, verbLayer);
    canvas.append(root);

    /* ---------- Boxes ---------- */
    var nodes = {};
    boxList.forEach(function (box) { boxLayer.append(nodes[box.table.name] = drawBox(box, kind)); });

    /* ---------- Lines ---------- */
    var links = DB.relationships.map(function (r) {
      var from = plan.boxes[r.from], to = plan.boxes[r.to];
      var same = from.column === to.column, rightward = to.column > from.column;
      var link = {
        r: r, same: same,
        a: { box: from, dir: same || rightward ? 1 : -1, band: bandOf(from, kind, r.column), other: to },
        b: { box: to, dir: same || !rightward ? 1 : -1, band: bandOf(to, kind, pkOf(to.table)[0]), other: from },
        line: svg('path'), ends: svg('path'), circleA: svg('circle', { r: 4 }), circleB: svg('circle', { r: 4 }),
        verb: svg('text', { 'class': 'verb' }, r.label)
      };
      link.group = svg('g', { 'class': 'link', 'data-from': r.from, 'data-to': r.to }, link.line, link.ends, link.circleA, link.circleB);
      lineLayer.append(link.group);
      verbLayer.append(link.verb);
      return link;
    });

    function visible(link) { return !(hubBox.checked && link.r.to === HUB); }

    // Ends sharing a side are spread evenly, in the order of what they lead to.
    function spreadEnds(shown) {
      var slots = {};
      shown.forEach(function (link) {
        [link.a, link.b].forEach(function (end) {
          var key = end.box.table.name + '|' + end.dir + '|' + end.band.key;
          (slots[key] = slots[key] || []).push(end);
        });
      });
      Object.keys(slots).forEach(function (key) {
        slots[key].sort(function (p, q) { return (p.other.y + p.other.h / 2) - (q.other.y + q.other.h / 2) || p.other.x - q.other.x; })
          .forEach(function (end, i, all) {
            end.x = end.box.x + (end.dir > 0 ? end.box.w : 0);
            end.y = end.band.top + end.band.height * (i + 0.5) / all.length;
          });
      });
    }

    function placeCircle(circle, x, y) {
      circle.toggleAttribute('hidden', x === undefined);
      if (x === undefined) return;
      circle.setAttribute('cx', x);
      circle.setAttribute('cy', y);
    }

    // Puts the verb on its line, in the first spot clear of boxes and of other verbs.
    function placeVerb(link, p, taken) {
      var width = textWidth(link.r.label, 11, 600) + 8, best = null, bestCost = Infinity;
      for (var i = 0; i < 91 && bestCost > 0; i++) {
        var point = bezier(p, 0.5 + (i % 2 ? -1 : 1) * Math.ceil(i / 2) * 0.0097);
        var spot = { x: point.x - width / 2, y: point.y - 8, w: width, h: 16 }, cost = 0;
        boxList.forEach(function (box) { if (overlaps(spot, box)) cost += 10; });
        taken.forEach(function (other) { if (overlaps(spot, other)) cost += 1; });
        if (cost < bestCost) { bestCost = cost; best = spot; }
      }
      taken.push(best);
      link.verb.setAttribute('x', best.x + width / 2);
      link.verb.setAttribute('y', best.y + 12);
    }

    function routeLines() {
      var shown = links.filter(visible), loops = {}, taken = [];
      spreadEnds(shown);
      shown.forEach(function (link) {
        var a = link.a, b = link.b, pull;
        if (link.same) {
          // Loops in one gutter get different depths, so they do not lie on top of each other.
          var n = loops[a.box.column] = (loops[a.box.column] || 0) + 1;
          pull = Math.min(62 + Math.abs(a.y - b.y) * 0.06, 92) + (n % 4) * 14;
        } else pull = Math.max(70, Math.abs(b.x - a.x) * 0.45);
        var p = [a.x, a.y, a.x + pull * a.dir, a.y, b.x + pull * b.dir, b.y, b.x, b.y];
        link.line.setAttribute('d', 'M' + p[0] + ' ' + p[1] + 'C' + p.slice(2).join(' '));
        var start = endShape(link.r.fromCard, a.x, a.y, a.dir), finish = endShape(link.r.toCard, b.x, b.y, b.dir);
        link.ends.setAttribute('d', start.path + finish.path);
        placeCircle(link.circleA, start.circle, a.y);
        placeCircle(link.circleB, finish.circle, b.y);
        placeVerb(link, p, taken);
      });
    }

    function applyToggles() {
      links.forEach(function (link) {
        // SVG elements have no .hidden property, so use the attribute.
        link.group.toggleAttribute('hidden', !visible(link));
        link.verb.toggleAttribute('hidden', !visible(link) || !nameBox.checked);
      });
      $('[data-count]', panel).textContent = links.filter(visible).length + ' of ' + plural(links.length, 'line') + ' shown';
    }

    /* ---------- Highlight ---------- */
    function highlight(name) {
      var near = {};
      root.classList.toggle('focused', Boolean(name));
      links.forEach(function (link) {
        var on = Boolean(name) && visible(link) && (link.r.from === name || link.r.to === name);
        link.group.classList.toggle('on', on);
        link.verb.classList.toggle('on', on);
        if (on) near[link.r.from] = near[link.r.to] = true;
      });
      if (name) near[name] = true;
      Object.keys(nodes).forEach(function (key) {
        nodes[key].classList.toggle('on', Boolean(near[key]));
        nodes[key].classList.toggle('picked', key === name);
        nodes[key].setAttribute('aria-pressed', String(key === pinned));
      });
      if (!name) {
        info.replaceChildren(el('span', {}, 'Hover a table to see its relationships. Click to keep it selected.'));
        info.removeAttribute('title');
        return;
      }
      var out = relationText(DB.relationships.filter(function (r) { return r.from === name; }), 'to', true);
      var back = relationText(DB.relationships.filter(function (r) { return r.to === name; }), 'from', false);
      info.replaceChildren(el('a', { href: '#table-' + name }, name), el('span', {}, ' points to '), out, el('span', {}, ' · referenced by '), back);
      info.title = name + ' points to ' + out + ' · referenced by ' + back;
    }
    function pick(name) { pinned = pinned === name ? null : name; highlight(pinned); }
    function letGo() { pinned = null; highlight(null); }
    function nodeName(event) { var node = event.target.closest('.node'); return node ? node.dataset.table : null; }

    root.addEventListener('pointerover', function (event) { if (!pinned && event.pointerType !== 'touch') highlight(nodeName(event)); });
    root.addEventListener('pointerleave', function () { if (!pinned) highlight(null); });
    canvas.addEventListener('click', function (event) {
      var name = nodeName(event);
      if (name) pick(name); else letGo();
    });
    root.addEventListener('keydown', function (event) {
      var name = nodeName(event);
      if (name && (event.key === 'Enter' || event.key === ' ')) { event.preventDefault(); pick(name); }
      if (event.key === 'Escape') letGo();
    });

    /* ---------- Zoom ---------- */
    function setScale(next) {
      var before = scale, cx = canvas.scrollLeft + canvas.clientWidth / 2, cy = canvas.scrollTop + canvas.clientHeight / 2;
      scale = Math.max(0.1, Math.min(3, next));
      root.setAttribute('width', Math.floor(plan.width * scale));
      root.setAttribute('height', Math.floor(plan.height * scale));
      canvas.scrollLeft = cx * scale / before - canvas.clientWidth / 2;
      canvas.scrollTop = cy * scale / before - canvas.clientHeight / 2;
      $('[data-scale]', panel).textContent = Math.round(scale * 100) + '%';
    }
    function fit() {
      zoomedByHand = false;
      if (!canvas.clientWidth) return; // a hidden tab has no size yet
      var best = Math.min(canvas.clientWidth / plan.width, canvas.clientHeight / plan.height);
      // On a phone the whole drawing would be unreadable, so stop earlier and let it scroll.
      var phone = canvas.clientWidth < 700;
      setScale(phone ? Math.max(best, 0.34) : best);
      if (phone) canvas.scrollLeft = canvas.scrollTop = 0;
    }
    $('.zoom', panel).addEventListener('click', function (event) {
      var action = event.target.dataset.zoom;
      if (action === 'fit') fit();
      else if (action) { zoomedByHand = true; setScale(scale * (action === 'in' ? 1.25 : 0.8)); }
    });

    /* ---------- Toolbar and legends ---------- */
    $('[data-hub-label]', panel).textContent = 'Hide links to ' + HUB;
    nameBox.checked = kind === 'er';
    hubBox.addEventListener('change', function () { routeLines(); applyToggles(); highlight(pinned); });
    nameBox.addEventListener('change', applyToggles);
    DB.groups.forEach(function (g) {
      $('[data-legend]', panel).append(el('li', { 'class': 'group-' + g.id }, el('span', { 'class': 'swatch' }), g.name));
    });
    [['one', 'exactly one'], ['zeroOne', 'zero or one'], ['many', 'one or more'], ['zeroMany', 'zero or more']].forEach(function (item) {
      var shape = endShape(item[0], 2, 9, 1);
      var picture = svg('svg', { viewBox: '0 0 34 18', 'aria-hidden': 'true' },
        svg('g', { 'class': 'link' }, svg('path', { d: 'M2 9H34' }), svg('path', { d: shape.path }),
          shape.circle === undefined ? null : svg('circle', { cx: shape.circle, cy: 9, r: 4 })));
      $('[data-notation]', panel).append(el('li', {}, picture, item[1]));
    });

    routeLines();
    applyToggles();
    highlight(null);
    setScale(1);
    fit();
    return { refit: function () { if (!zoomedByHand) fit(); } };
  }

  /* ==================== Tables tab ==================== */

  function groupTitle(tag, className, g) {
    return el(tag, { 'class': className }, el('span', { 'class': 'swatch' }), g.name);
  }

  function constraintLines(t) {
    var lines = [];
    (t.uniques || []).forEach(function (u) { lines.push('Unique together: ' + u.join(', ')); });
    (t.filtered || []).forEach(function (f) { lines.push('Unique ' + f.columns.join(', ') + ' where ' + f.where); });
    (t.checks || []).forEach(function (k) { lines.push('Check: ' + k.sql); });
    (t.compositeFks || []).forEach(function (k) { lines.push('Must match together: ' + k.columns.join(', ') + ' → ' + k.to + ' (' + k.refColumns.join(', ') + ')'); });
    return lines;
  }

  function relationList(title, list, side) {
    var box = el('div', {}, el('b', {}, title));
    list.forEach(function (r, i) {
      if (i) box.append(', ');
      box.append(el('a', { href: '#table-' + r[side] }, r[side]), ' (' + r.column + ')');
    });
    if (!list.length) box.append('nothing');
    return box;
  }

  function columnRow(c) {
    var details = el('td');
    if (c.note) details.append(c.note + (c.enum ? ': ' : ' '));
    if (c.enum) details.append(el('code', { 'class': 'values' }, c.enum.join(' | ')), ' ');
    if (c.default) details.append(el('span', { 'class': 'muted' }, 'default ' + c.default));
    var flags = el('td');
    chipsOf(c).forEach(function (flag) { flags.append(el('span', { 'class': 'flag ' + flag }, flag.toUpperCase())); });
    if (c.null) flags.append(el('span', { 'class': 'flag' }, 'NULL'));
    return el('tr', {}, el('td', {}, el('code', {}, c.name)), el('td', {}, el('code', {}, c.type)), flags, details);
  }

  function dataTable(headings, rows) {
    var head = el('tr'), body = el('tbody');
    headings.forEach(function (text) { head.append(el('th', { scope: 'col' }, text)); });
    rows.forEach(function (row) { body.append(row); });
    return el('div', { 'class': 'scroll' }, el('table', {}, el('thead', {}, head), body));
  }

  function tableCard(t) {
    var card = el('article', { 'class': 'card group-' + t.group, id: 'table-' + t.name },
      el('header', {}, el('a', { href: '#table-' + t.name }, t.name), el('span', {}, plural(t.columns.length, 'column'))),
      el('p', {}, t.description),
      dataTable(['Column', 'Type', 'Flags', 'Details'], t.columns.map(columnRow)));
    var lines = constraintLines(t);
    if (lines.length) {
      var list = el('ul', { 'class': 'constraints' });
      lines.forEach(function (line) { list.append(el('li', {}, line)); });
      card.append(list);
    }
    card.append(el('footer', {},
      relationList('Points to', DB.relationships.filter(function (r) { return r.from === t.name; }), 'to'),
      relationList('Referenced by', DB.relationships.filter(function (r) { return r.to === t.name; }), 'from')));
    return card;
  }

  function renderTables() {
    var index = $('#tableIndex'), cards = $('#tableCards');
    DB.groups.forEach(function (g) {
      var list = el('ul');
      cards.append(groupTitle('h2', 'groupHead group-' + g.id, g), el('p', { 'class': 'muted' }, g.description));
      DB.tables.filter(function (t) { return t.group === g.id; }).forEach(function (t) {
        list.append(el('li', {}, el('a', { href: '#table-' + t.name }, t.name)));
        cards.append(tableCard(t));
      });
      index.append(el('div', { 'class': 'group-' + g.id }, groupTitle('h2', '', g), list));
    });
  }

  /* ==================== SQL tab ==================== */

  function renderSql() {
    var text = buildSql(), status = $('#sqlStatus'), timer;
    $('#sqlText').textContent = text;
    function say(message) {
      status.textContent = message;
      clearTimeout(timer);
      timer = setTimeout(function () { status.textContent = ''; }, 4000);
    }
    function copyOldWay() {
      var area = el('textarea', { readonly: '', 'class': 'skip', 'aria-label': 'SQL script' });
      area.value = text;
      document.body.append(area);
      area.select();
      var ok = false;
      try { ok = document.execCommand('copy'); } catch (error) { ok = false; }
      area.remove();
      $('#copySql').focus();
      say(ok ? 'Copied' : 'Copy was blocked. Select the script and press Ctrl+C.');
    }
    $('#copySql').addEventListener('click', function () {
      if (!navigator.clipboard) return copyOldWay();
      navigator.clipboard.writeText(text).then(function () { say('Copied'); }, copyOldWay);
    });
    $('#downloadSql').addEventListener('click', function () {
      // The byte order mark tells SQL Server tools that the file is UTF-8.
      var url = URL.createObjectURL(new Blob(['﻿' + text], { type: 'application/sql' }));
      var link = el('a', { href: url, download: DB.fileName });
      document.body.append(link);
      link.click();
      link.remove();
      setTimeout(function () { URL.revokeObjectURL(url); }, 1000);
      say('Downloaded ' + DB.fileName);
    });
  }

  /* ==================== Rules tab ==================== */

  function renderRules() {
    var panel = $('#panel-rules');
    DB.rules.forEach(function (section) {
      var list = el('ul', { 'class': 'rules' });
      section.items.forEach(function (item) {
        var small = el('small', {}, item.by + ' · ');
        item.tables.forEach(function (name, i) { small.append(i ? ', ' : '', el('a', { href: '#table-' + name }, name)); });
        list.append(el('li', {}, item.text, small));
      });
      panel.append(el('h2', {}, section.title), list);
    });
    var appList = el('ul', { 'class': 'rules' });
    DB.appRules.forEach(function (text) { appList.append(el('li', {}, text)); });
    panel.append(el('h2', {}, 'Left to the application'),
      el('p', { 'class': 'muted' }, 'Constraints alone cannot express these, so the code that saves the data has to check them.'), appList);

    var maps = el('div', { 'class': 'maps' });
    DB.statusMaps.forEach(function (map) {
      var rows = map.values.map(function (v) {
        return el('tr', {}, el('td', {}, v[3] ? el('span', { 'class': 'muted' }, 'worked out') : el('code', {}, v[0])), el('td', {}, v[1]), el('td', {}, v[2]));
      });
      maps.append(el('figure', {},
        el('figcaption', {}, map.title + ' ', el('a', { href: '#table-' + map.table }, el('code', {}, map.table + '.' + map.column))),
        dataTable(['Stored', 'People see', 'Meaning'], rows)));
    });
    panel.append(el('h2', {}, 'Stored statuses and what people see'), maps);
  }

  /* ==================== Tabs ==================== */

  var tabs = [].slice.call(document.querySelectorAll('[role="tab"]'));
  var shortName = function (tab) { return tab.id.replace('tab-', ''); };

  function showTab(tab, byUser) {
    tabs.forEach(function (other) {
      var on = other === tab;
      other.setAttribute('aria-selected', String(on));
      other.tabIndex = on ? 0 : -1;
      document.getElementById(other.getAttribute('aria-controls')).hidden = !on;
    });
    if (diagrams[shortName(tab)]) diagrams[shortName(tab)].refit();
    if (byUser) {
      tab.focus();
      history.replaceState(null, '', '#' + shortName(tab));
      window.scrollTo(0, 0);
    }
  }

  function openHash() {
    var hash = location.hash.slice(1), card = hash.indexOf('table-') === 0 && document.getElementById(hash);
    if (card) {
      showTab($('#tab-tables'));
      card.scrollIntoView();
      card.classList.add('flash');
      setTimeout(function () { card.classList.remove('flash'); }, 1500);
    } else if (document.getElementById('tab-' + hash)) showTab(document.getElementById('tab-' + hash));
  }

  $('[role="tablist"]').addEventListener('click', function (event) {
    var tab = event.target.closest('[role="tab"]');
    if (tab) showTab(tab, true);
  });
  $('[role="tablist"]').addEventListener('keydown', function (event) {
    var i = tabs.indexOf(document.activeElement);
    var next = { ArrowRight: i + 1, ArrowLeft: i - 1, Home: 0, End: tabs.length - 1 }[event.key];
    if (i < 0 || next === undefined) return;
    event.preventDefault();
    showTab(tabs[(next + tabs.length) % tabs.length], true);
  });
  // Clicking an anchor that is already in the address bar fires no hashchange.
  document.addEventListener('click', function (event) {
    var link = event.target.closest('a[href^="#table-"]');
    if (link && link.getAttribute('href') === location.hash) openHash();
  });
  window.addEventListener('hashchange', openHash);
  window.addEventListener('resize', function () {
    Object.keys(diagrams).forEach(function (key) { diagrams[key].refit(); });
  });

  /* ==================== Start ==================== */

  var columnCount = DB.tables.reduce(function (n, t) { return n + t.columns.length; }, 0);
  $('#summary').textContent = [plural(DB.tables.length, 'table'), plural(columnCount, 'column'), plural(DB.relationships.length, 'relationship')].join(', ') + ' · ' + DB.dialect;
  document.querySelectorAll('[data-diagram]').forEach(function (panel) { diagrams[panel.dataset.diagram] = createDiagram(panel); });
  renderTables();
  renderSql();
  renderRules();
  openHash();
})();
