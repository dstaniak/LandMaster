// Diagram interface adapted from ClipMaker/Docs/ClassMap.html.
"use strict";
(() => {
  const data = JSON.parse(document.getElementById("map-data").textContent);
  const nodes = new Map(data.nodes.map(row => [row[0], {
    id: row[0], name: row[1], group: row[2], role: row[3], description: row[4], sources: row[5], type: row[6] || "class"
  }]));
  const edges = data.edges.map((row, i) => ({ id: i, from: row[0], to: row[1], kind: row[2], label: row[3], source: row[4], views: row[5].split(",") }));
  const views = new Map(data.views.map(view => [view.id, view]));
  const kinds = { use: "używa", own: "tworzy / posiada", binding: "binding UI", event: "zdarzenie", inherit: "dziedziczy" };
  const shortKinds = { use: "używa", own: "posiada", binding: "wiąże", event: "zdarzenie", inherit: "dziedziczy" };
  const svg = document.getElementById("graph");
  const picker = document.getElementById("class-picker");
  const detail = document.getElementById("detail");
  const operationDialog = document.getElementById("operation-dialog");
  const operationTitle = document.getElementById("operation-title");
  const operationContent = document.getElementById("operation-content");
  const NS = "http://www.w3.org/2000/svg";
  const W = 276, H = 124, X_STEP = 406, Y_STEP = 178, PAD = 55;
  let currentView = "overview", selected = null, positions = new Map(), visibleEdges = [], extent;
  let camera = { x: 0, y: 0, w: 1000, h: 800 }, fittedCamera, drag = null;

  function element(tag, attributes = {}, text) {
    const el = document.createElementNS(NS, tag);
    Object.entries(attributes).forEach(([key, value]) => el.setAttribute(key, value));
    if (text !== undefined) el.textContent = text;
    return el;
  }

  function html(tag, className, text) {
    const el = document.createElement(tag);
    if (className) el.className = className;
    if (text !== undefined) el.textContent = text;
    return el;
  }

  function sourceLink(source) {
    const link = html("a", "", source.path + ":" + source.line);
    link.href = "../" + source.path.split("/").map(encodeURIComponent).join("/");
    link.target = "_blank";
    link.rel = "noopener";
    link.title = "Otwórz plik źródłowy; numer linii podano w etykiecie";
    return link;
  }

  function wrap(text, limit) {
    const words = text.split(/\s+/), lines = [];
    let line = "";
    for (const word of words) {
      if (line && (line + " " + word).length > limit) { lines.push(line); line = word; }
      else line += (line ? " " : "") + word;
    }
    if (line) lines.push(line);
    return lines;
  }

  function nameLines(name) {
    if (name.length <= 27) return [name];
    const tokens = name.match(/[A-Z][a-z0-9]*|[^A-Z]+/g) || [name];
    const lines = [""];
    for (const token of tokens) {
      if (lines[lines.length - 1].length + token.length > 24) lines.push(token);
      else lines[lines.length - 1] += token;
    }
    return lines;
  }

  function buildMarkers() {
    const defs = element("defs");
    for (const [id, hollow] of [["arrow", false], ["inheritance", true], ["active-arrow", false], ["active-inheritance", true]]) {
      const marker = element("marker", { id, viewBox: "0 0 12 12", refX: 11, refY: 6, markerWidth: hollow ? 10 : 8, markerHeight: hollow ? 10 : 8, orient: "auto-start-reverse" });
      marker.append(element("path", { d: "M1 1 L11 6 L1 11 Z", fill: hollow ? "var(--panel)" : id.startsWith("active") ? "var(--selected)" : "var(--line)", stroke: id.startsWith("active") ? "var(--selected)" : "var(--line)", "stroke-width": 1 }));
      defs.append(marker);
    }
    for (const id of ["diamond", "active-diamond"]) {
      const marker = element("marker", { id, viewBox: "0 0 12 12", refX: 1, refY: 6, markerWidth: 8, markerHeight: 8, orient: "auto" });
      marker.append(element("path", { d: "M1 6 L6 2 L11 6 L6 10 Z", fill: id.startsWith("active") ? "var(--selected)" : "var(--line)" }));
      defs.append(marker);
    }
    return defs;
  }

  function buildLegends() {
    const legend = document.getElementById("relation-legend");
    for (const [kind, label] of Object.entries(kinds).filter(([kind]) => edges.some(edge => edge.kind === kind))) {
      const item = html("span");
      const icon = element("svg", { viewBox: "0 0 42 16", "aria-hidden": "true" });
      const path = element("path", { d: "M2 8 H34", fill: "none", stroke: "var(--line)", "stroke-width": 1.5 });
      if (kind === "binding") path.setAttribute("stroke-dasharray", "7 4");
      if (kind === "event") path.setAttribute("stroke-dasharray", "2 3");
      if (kind === "inherit") path.setAttribute("stroke-dasharray", "7 3");
      icon.append(path, element("path", { d: "M30 4 L38 8 L30 12 Z", fill: kind === "inherit" ? "var(--panel)" : "var(--line)", stroke: "var(--line)" }));
      if (kind === "own") icon.append(element("path", { d: "M1 8 L5 4 L9 8 L5 12 Z", fill: "var(--line)" }));
      item.append(icon, document.createTextNode(label)); legend.append(item);
    }
    const groupLegend = document.getElementById("group-legend");
    for (const [group, label] of Object.entries(data.groups)) {
      const item = html("span", "", label); item.style.setProperty("--group-color", `var(--${group})`); groupLegend.append(item);
    }
  }

  function port(box, side, offset) {
    if (side === "left" || side === "right") return { x: box.x + (side === "right" ? W : 0), y: box.y + H / 2 + offset };
    return { x: box.x + W / 2 + offset, y: box.y + (side === "bottom" ? H : 0) };
  }

  function outward(point, side) {
    return { x: point.x + (side === "left" ? -50 : side === "right" ? 50 : 0), y: point.y + (side === "top" ? -26 : side === "bottom" ? 26 : 0) };
  }

  function intersectsSegment(a, b, box) {
    if (a.x === b.x) return a.x > box.x && a.x < box.x + box.w && Math.max(a.y, b.y) > box.y && Math.min(a.y, b.y) < box.y + box.h;
    return a.y > box.y && a.y < box.y + box.h && Math.max(a.x, b.x) > box.x && Math.min(a.x, b.x) < box.x + box.w;
  }

  // Route through the spaces around class boxes. Reusing a segment adds a cost,
  // keeping parallel relations apart without making the layout move on selection.
  function route(start, end, used) {
    const boxes = [...positions.values()].map(p => ({ x: p.x - 12, y: p.y - 12, w: W + 24, h: H + 24 }));
    const xs = new Set([start.x, end.x, 20, extent.w - 20]);
    const ys = new Set([start.y, end.y, 20, extent.h - 20]);
    for (const p of positions.values()) {
      xs.add(p.x - 50); xs.add(p.x + W + 50);
      ys.add(p.y - 26); ys.add(p.y + H + 26);
    }
    const x = [...xs].sort((a,b) => a-b), y = [...ys].sort((a,b) => a-b), width = x.length;
    const index = p => y.indexOf(p.y) * width + x.indexOf(p.x);
    const point = i => ({ x: x[i % width], y: y[Math.floor(i / width)] });
    const first = index(start), last = index(end);
    const queue = [{ i: first, cost: 0, score: 0, axis: "", key: first + ":" }];
    const costs = new Map([[first + ":", 0]]), previous = new Map();
    let finalKey;
    while (queue.length) {
      queue.sort((a,b) => b.score-a.score);
      const current = queue.pop();
      if (current.cost !== costs.get(current.key)) continue;
      if (current.i === last) { finalKey = current.key; break; }
      const p = point(current.i), col = current.i % width, row = Math.floor(current.i / width);
      const neighbors = [];
      if (col > 0) neighbors.push(current.i - 1);
      if (col < width - 1) neighbors.push(current.i + 1);
      if (row > 0) neighbors.push(current.i - width);
      if (row < y.length - 1) neighbors.push(current.i + width);
      for (const next of neighbors) {
        const q = point(next);
        if (boxes.some(box => intersectsSegment(p, q, box))) continue;
        const axis = p.x === q.x ? "y" : "x", key = next + ":" + axis;
        const segment = [p.x,p.y,q.x,q.y].join(",");
        const reverse = [q.x,q.y,p.x,p.y].join(",");
        const reuse = used.has(segment) || used.has(reverse);
        const cost = current.cost + Math.abs(p.x-q.x) + Math.abs(p.y-q.y) + (current.axis && current.axis !== axis ? 18 : 0) + (reuse ? 50 : 0);
        if (cost >= (costs.get(key) ?? Infinity)) continue;
        costs.set(key, cost); previous.set(key, current.key);
        queue.push({ i: next, axis, key, cost, score: cost + Math.abs(q.x-end.x) + Math.abs(q.y-end.y) });
      }
    }
    if (!finalKey) throw new Error("Nie można wyznaczyć trasy relacji.");
    const points = [];
    for (let key = finalKey; key; key = previous.get(key)) points.unshift(point(Number(key.split(":")[0])));
    for (let i = 1; i < points.length; i++) used.add([points[i-1].x,points[i-1].y,points[i].x,points[i].y].join(","));
    return points.filter((p,i,all) => !i || i === all.length-1 || !((all[i-1].x === p.x && all[i+1].x === p.x) || (all[i-1].y === p.y && all[i+1].y === p.y)));
  }

  function roundedPath(points) {
    let path = `M${points[0].x} ${points[0].y}`;
    for (let i = 1; i < points.length-1; i++) {
      const previous = points[i-1], p = points[i], next = points[i+1];
      const before = Math.hypot(p.x-previous.x, p.y-previous.y), after = Math.hypot(next.x-p.x, next.y-p.y);
      const radius = Math.min(7, before/2, after/2);
      const a = { x: p.x+(previous.x-p.x)*radius/before, y:p.y+(previous.y-p.y)*radius/before };
      const b = { x: p.x+(next.x-p.x)*radius/after, y:p.y+(next.y-p.y)*radius/after };
      path += ` L${a.x} ${a.y} Q${p.x} ${p.y} ${b.x} ${b.y}`;
    }
    const last = points[points.length-1]; return path + ` L${last.x} ${last.y}`;
  }

  function overlap(a,b) { return a.x < b.x+b.w && a.x+a.w > b.x && a.y < b.y+b.h && a.y+a.h > b.y; }

  function labelPosition(points, text, occupied) {
    const width = text.length*6.5 + 14, height = 22;
    const boxes = [...positions.values()].map(p => ({x:p.x-5,y:p.y-5,w:W+10,h:H+10}));
    const segments = points.slice(1).map((p,i) => ({a:points[i],b:p,length:Math.hypot(p.x-points[i].x,p.y-points[i].y)})).sort((a,b) => b.length-a.length);
    for (const segment of segments) {
      if (segment.length < 12) continue;
      for (const fraction of [.5,.3,.7,.15,.85,.05,.95]) {
        const cx = segment.a.x+(segment.b.x-segment.a.x)*fraction, cy = segment.a.y+(segment.b.y-segment.a.y)*fraction;
        const box = { x:cx-width/2,y:cy-height/2,w:width,h:height };
        if (box.x < 4 || box.y < 4 || box.x+box.w > extent.w-4 || box.y+box.h > extent.h-4) continue;
        if (boxes.some(b=>overlap(box,b)) || occupied.some(b=>overlap(box,b))) continue;
        occupied.push({x:box.x-3,y:box.y-3,w:box.w+6,h:box.h+6});
        return { ...box, cx, cy };
      }
    }
    return null;
  }

  function drawEdges() {
    const layer = element("g", { id: "edges" }), used = new Set(), occupied = [], counts = new Map();
    visibleEdges.forEach(edge => {
      const a = positions.get(edge.from), b = positions.get(edge.to);
      const sideA = a.x !== b.x ? (a.x < b.x ? "right" : "left") : (a.y < b.y ? "bottom" : "top");
      const sideB = sideA === "right" ? "left" : sideA === "left" ? "right" : sideA === "bottom" ? "top" : "bottom";
      edge.sides = [sideA,sideB];
      for (const [id,side] of [[edge.from,sideA],[edge.to,sideB]]) counts.set(id+side,(counts.get(id+side)||0)+1);
    });
    const slots = new Map();
    for (const edge of visibleEdges) {
      const ports = [edge.from,edge.to].map((id,i) => {
        const side = edge.sides[i], key = id+side, count = counts.get(key), slot = slots.get(key)||0;
        slots.set(key,slot+1);
        const spread = side === "left" || side === "right" ? 75 : 160;
        const offset = count === 1 ? 0 : (slot/(count-1)-.5)*spread;
        return port(positions.get(id),side,offset);
      });
      const routed = route(outward(ports[0],edge.sides[0]),outward(ports[1],edge.sides[1]),used);
      const fullRoute = [ports[0],...routed,ports[1]];
      const distinct = fullRoute.filter((p,i,all) => !i || p.x !== all[i-1].x || p.y !== all[i-1].y);
      const points = distinct.filter((p,i,all) => !i || i === all.length-1 || !((all[i-1].x === p.x && all[i+1].x === p.x) || (all[i-1].y === p.y && all[i+1].y === p.y)));
      const group = element("g", { class: "edge " + edge.kind, "data-edge-id":edge.id, "data-from":edge.from, "data-to":edge.to });
      group.append(element("title",{},`${nodes.get(edge.from).name} → ${nodes.get(edge.to).name}: ${edge.label}`));
      const path = element("path", { d:roundedPath(points), class:"edge-path", "marker-end":`url(#${edge.kind === "inherit" ? "inheritance" : "arrow"})` });
      if (edge.kind === "own") path.setAttribute("marker-start","url(#diamond)");
      group.append(path);
      const label = shortKinds[edge.kind];
      const box = labelPosition(points,label,occupied);
      if (box) {
        const tag = element("g", { class:"edge-label" });
        tag.append(element("rect",{x:box.x,y:box.y,width:box.w,height:box.h,rx:4}),element("text",{x:box.cx,y:box.cy},label)); group.append(tag);
      } else {
        // A crowded connector still has a full accessible label in its title,
        // and the exact relationship is listed in both endpoint detail panels.
        group.setAttribute("data-label-hidden","true");
      }
      layer.append(group);
    }
    return layer;
  }

  function drawNodes() {
    const layer = element("g", { id:"nodes" });
    for (const [id,p] of positions) {
      const node = nodes.get(id), group = element("g", { class:"node", transform:`translate(${p.x} ${p.y})`, "data-node-id":id, role:"button", tabindex:0, "aria-label":node.name+". "+node.role, "aria-pressed":"false" });
      group.style.setProperty("--node-color",`var(--${node.group})`);
      group.append(element("title",{},node.name+" — "+node.role));
      group.append(element("rect",{width:W,height:H,rx:8,class:"node-bg"}),element("rect",{x:0,y:14,width:4,height:H-28,rx:2,class:"node-accent"}));
      group.append(element("text",{x:16,y:22,class:"node-type"},node.type === "group" ? "GRUPA · KONTEKST" : data.groups[node.group].toUpperCase()));
      const nameBox = element("svg", { x:16, y:31, width:W-32, height:40, overflow:"hidden" });
      const nameContent = element("g", { class:"node-name-content" });
      nameLines(node.name).forEach((line,i)=>nameContent.append(element("text",{x:0,y:i*19,class:"node-name"},line)));
      nameBox.append(nameContent); group.append(nameBox);
      wrap(node.role,38).forEach((line,i)=>group.append(element("text",{x:16,y:87+i*17,class:"node-role"},line)));
      group.addEventListener("click",()=> { if (!drag?.moved) selectNode(id); });
      group.addEventListener("keydown",event=> { if (event.key === "Enter" || event.key === " ") {event.preventDefault();selectNode(id);} });
      layer.append(group);
    }
    return layer;
  }

  function fitNodeNames() {
    for (const content of svg.querySelectorAll(".node-name-content")) {
      // Measure after insertion so the browser uses the actual font metrics.
      const bounds = content.getBBox();
      if (!bounds.width || !bounds.height) continue;
      const box = content.parentElement;
      const scale = Math.min(1, Number(box.getAttribute("width")) / bounds.width,
        Number(box.getAttribute("height")) / bounds.height);
      content.setAttribute("transform", `scale(${scale}) translate(${-bounds.x} ${-bounds.y})`);
    }
  }

  function showView(id, keepSelection = false) {
    currentView = id;
    const view = views.get(id);
    if (!keepSelection) selected = null;
    positions = new Map();
    const maxRows = Math.max(...view.columns.map(column=>column.length));
    view.columns.forEach((column,c)=>column.forEach((node,r)=>positions.set(node,{x:PAD+c*X_STEP,y:PAD+r*Y_STEP})));
    extent = {w:PAD*2+(view.columns.length-1)*X_STEP+W,h:PAD*2+(maxRows-1)*Y_STEP+H};
    visibleEdges = edges.filter(edge=>edge.views.includes(id) && positions.has(edge.from) && positions.has(edge.to));
    document.getElementById("view-title").textContent = view.title;
    document.getElementById("view-description").textContent = view.description;
    document.getElementById("graph-description").textContent = `${view.title}: ${positions.size} klas lub grup, ${visibleEdges.length} relacji. Opisy i dowody w panelu klasy.`;
    for (const button of document.querySelectorAll("#views button")) button.setAttribute("aria-pressed",String(button.dataset.view === id));
    svg.querySelectorAll("defs, #edges, #nodes").forEach(el=>el.remove());
    svg.append(buildMarkers(),drawEdges(),drawNodes());
    fitNodeNames();
    picker.replaceChildren(new Option("Wybierz klasę…",""));
    [...positions.keys()].sort((a,b)=>nodes.get(a).name.localeCompare(nodes.get(b).name,"pl")).forEach(id=>picker.add(new Option(nodes.get(id).name,id)));
    fit(); updateSelection();
  }

  function relationSection(title, relations, incoming = false) {
    if (!relations.length) return;
    detail.append(html("h3","",title));
    for (const edge of relations) {
      const other = nodes.get(incoming ? edge.from : edge.to), row = html("div","relation");
      const button = html("button","",other.name); button.type="button";
      button.addEventListener("click",()=>selectNode(other.id));
      row.append(button,html("p","label",`${kinds[edge.kind]} · ${edge.label}`));
      const evidence = html("details"), summary = html("summary","","Miejsce w kodzie");
      evidence.append(summary,sourceLink(edge.source),html("code","",edge.source.excerpt));
      row.append(evidence); detail.append(row);
    }
  }

  function updateDetail() {
    detail.replaceChildren();
    if (!selected) {
      detail.append(html("span","eyebrow","Jak czytać mapę"),html("h2","","Wybierz klasę"),html("p","","Kliknięcie podświetla bezpośrednie powiązania. Panel pokazuje również relacje z innych modułów; kliknięcie ich nazwy przenosi do odpowiedniego widoku."));
      detail.append(html("h3","","Od danych do obrazu"),html("p","","TerrainMap generuje sektory 64 × 64 ze wspólnego ziarna. TerrainRenderer utrzymuje siatki i tekstury wokół widoku, zwalnia odległe zasoby i rysuje teren przez kamerę ortograficzną oraz shader."));
      detail.append(html("h3","","Obecny zakres"),html("p","","Kamera swobodnie przesuwa się poza początkowe 3 × 3 sektory, a nowe fragmenty terenu powstają bez szwów. Startuje przy 45°/45° i 10 px na jednostkę. WASD, QE, ZX, prawy i środkowy przycisk myszy oraz gesty macOS sterują widokiem. Lewy przycisk pozostaje dla akcji gry; symulacja jest kolejnym etapem."));
      detail.append(html("p","empty","To migawka wybranych klas. Pokazane strzałki są powiązaniami w kodzie; nie określają kolejności wykonywania. Pliki źródłowe otwierają się w nowej karcie, a numer linii podano przy odwołaniu."));
      return;
    }
    const node = nodes.get(selected);
    const badge = html("span","badge",data.groups[node.group]); badge.style.setProperty("--node-color",`var(--${node.group})`);
    detail.append(badge,html("h2","",node.name),html("p","",node.description));
    const operationTemplate = document.getElementById("operation-" + node.id);
    if (operationTemplate) {
      const button = html("button", "operation-button", "Opis działania");
      button.type = "button";
      button.setAttribute("aria-haspopup", "dialog");
      button.setAttribute("aria-controls", "operation-dialog");
      button.addEventListener("click", () => {
        operationTitle.textContent = node.name + " — opis działania";
        operationContent.replaceChildren(operationTemplate.content.cloneNode(true));
        document.body.classList.add("reading-operation");
        operationDialog.showModal();
        operationContent.scrollTop = 0;
        operationTitle.focus({ preventScroll: true });
      });
      detail.append(button);
    }
    detail.append(html("h3","","Pliki źródłowe"));
    const list = html("ul","source-list");
    for (const source of node.sources) {const li=html("li");li.append(sourceLink(source));list.append(li);}
    detail.append(list);
    const outgoing = edges.filter(e=>e.from===selected), incoming = edges.filter(e=>e.to===selected);
    relationSection("Korzysta z / tworzy / posiada",outgoing.filter(e=>e.kind!=="event"&&e.kind!=="inherit"));
    relationSection("Kto korzysta / tworzy / posiada",incoming.filter(e=>e.kind!=="event"&&e.kind!=="inherit"),true);
    relationSection("Wysyła zdarzenia do",outgoing.filter(e=>e.kind==="event"));
    relationSection("Odbiera zdarzenia od",incoming.filter(e=>e.kind==="event"),true);
    relationSection("Dziedziczy po",outgoing.filter(e=>e.kind==="inherit"));
    relationSection("Klasy pochodne",incoming.filter(e=>e.kind==="inherit"),true);
    if (!outgoing.length&&!incoming.length) detail.append(html("p","empty","W tej mapie nie wybrano bezpośrednich relacji tej klasy."));
  }

  function updateSelection() {
    const neighbors = new Set();
    if (selected) for (const edge of visibleEdges) {if(edge.from===selected)neighbors.add(edge.to);if(edge.to===selected)neighbors.add(edge.from);}
    for (const group of svg.querySelectorAll(".node")) {
      const id = group.dataset.nodeId;
      group.classList.toggle("selected",id===selected); group.classList.toggle("neighbor",neighbors.has(id));
      group.classList.toggle("dimmed",Boolean(selected)&&id!==selected&&!neighbors.has(id));
      group.setAttribute("aria-pressed",String(id===selected));
    }
    for (const group of svg.querySelectorAll(".edge")) {
      const hit = group.dataset.from===selected||group.dataset.to===selected;
      group.classList.toggle("hit",hit);group.classList.toggle("dimmed",Boolean(selected)&&!hit);
      const path=group.querySelector(".edge-path"), inheritance=group.classList.contains("inherit");
      path.setAttribute("marker-end",`url(#${hit?"active-":""}${inheritance?"inheritance":"arrow"})`);
      if(group.classList.contains("own"))path.setAttribute("marker-start",`url(#${hit?"active-":""}diamond)`);
    }
    picker.value=selected||"";document.getElementById("clear-selection").hidden=!selected;
    updateDetail();
  }

  function selectNode(id) {
    selected=id||null;
    if (selected&&!positions.has(selected)) {
      const target=data.views.find(view=>view.id!=="overview"&&view.columns.flat().includes(selected))||data.views.find(view=>view.columns.flat().includes(selected));
      showView(target.id,true);
    } else updateSelection();
    document.getElementById("selection-status").textContent=selected?`Wybrano ${nodes.get(selected).name}. Opis i powiązania są w panelu klasy.`:"Pokazano wszystkie powiązania.";
  }

  function setCamera(next) {
    camera=next;svg.setAttribute("viewBox",`${camera.x} ${camera.y} ${camera.w} ${camera.h}`);
    document.getElementById("zoom-value").textContent=Math.round(fittedCamera.w/camera.w*100)+"%";
  }

  function fit() {
    const rect = svg.getBoundingClientRect();
    if (!rect.width || !rect.height) return;
    const legend = document.getElementById("map-legend").getBoundingClientRect();
    const leftWidth = Math.max(1, legend.left - rect.left - 12);
    const aboveHeight = Math.max(1, legend.top - rect.top - 12);
    // Fit beside or above the legend, keeping the initial graph unobscured.
    // Zooming and panning can still use the whole canvas underneath it.
    const scaleLeft = Math.min(leftWidth / extent.w, rect.height / extent.h);
    const scaleAbove = Math.min(rect.width / extent.w, aboveHeight / extent.h);
    const scale = Math.max(scaleLeft, scaleAbove);
    fittedCamera = { x: 0, y: 0, w: rect.width / scale, h: rect.height / scale };
    setCamera({ ...fittedCamera });
  }

  function zoom(factor, clientX, clientY) {
    const rect=svg.getBoundingClientRect();
    const rx=clientX === undefined ? .5 : (clientX-rect.left)/rect.width, ry=clientY === undefined ? .5 : (clientY-rect.top)/rect.height;
    const width=Math.max(fittedCamera.w/4,Math.min(fittedCamera.w*1.7,camera.w*factor)), height=width*camera.h/camera.w;
    setCamera({x:camera.x+(camera.w-width)*rx,y:camera.y+(camera.h-height)*ry,w:width,h:height});
  }

  for(const view of data.views) {
    const button=html("button","",view.title);button.type="button";button.dataset.view=view.id;button.setAttribute("aria-pressed","false");
    button.addEventListener("click",()=>showView(view.id));document.getElementById("views").append(button);
  }
  picker.addEventListener("change",()=>selectNode(picker.value));
  document.getElementById("close-operation").addEventListener("click", () => operationDialog.close());
  operationDialog.addEventListener("close", () => document.body.classList.remove("reading-operation"));
  document.getElementById("clear-selection").addEventListener("click",()=>selectNode(null));
  document.getElementById("fit").addEventListener("click",fit);
  document.getElementById("zoom-in").addEventListener("click",()=>zoom(.8));
  document.getElementById("zoom-out").addEventListener("click",()=>zoom(1.25));
  svg.addEventListener("wheel",event=>{event.preventDefault();zoom(event.deltaY>0?1.1:1/1.1,event.clientX,event.clientY);},{passive:false});
  svg.addEventListener("pointerdown",event=> {
    if(event.target.closest(".node")||event.button!==0)return;
    drag={id:event.pointerId,x:event.clientX,y:event.clientY,start:{...camera},moved:false};svg.setPointerCapture(event.pointerId);svg.classList.add("dragging");
  });
  svg.addEventListener("pointermove",event=> {
    if(!drag||drag.id!==event.pointerId)return;
    const rect=svg.getBoundingClientRect(),dx=event.clientX-drag.x,dy=event.clientY-drag.y;
    if(Math.abs(dx)+Math.abs(dy)>3)drag.moved=true;
    setCamera({...drag.start,x:drag.start.x-dx*drag.start.w/rect.width,y:drag.start.y-dy*drag.start.h/rect.height});
  });
  function stopDrag(event){if(drag?.id===event.pointerId){drag=null;svg.classList.remove("dragging");}}
  svg.addEventListener("pointerup",stopDrag);svg.addEventListener("pointercancel",stopDrag);svg.addEventListener("lostpointercapture",stopDrag);
  window.addEventListener("keydown",event=>{if(event.key==="Escape" && !operationDialog.open)selectNode(null);});
  const resizeObserver = new ResizeObserver(()=>{if(extent)fit();});
  resizeObserver.observe(svg);
  resizeObserver.observe(document.getElementById("map-legend"));
  buildLegends();showView("overview");
})();
