// Oficina 3D de Andes Data (Lima). Primera persona con Three.js.
// Se carga como módulo después del script principal, que expone window.JUEGO.
const blobJS = txt => URL.createObjectURL(new Blob([txt], {type: 'text/javascript'}));
const threeURL = blobJS(document.getElementById('threeSrc').textContent);
const THREE = await import(threeURL);
// GLTFLoader de Three.js, con sus importaciones apuntando a la copia incrustada
async function cargadorGLTF() {
  const conThree = id => document.getElementById(id).textContent.replaceAll("from 'three'", `from '${threeURL}'`);
  const bguURL = blobJS(conThree('bguSrc'));
  const {GLTFLoader} = await import(blobJS(conThree('gltfSrc').replace("from '../utils/BufferGeometryUtils.js'", `from '${bguURL}'`)));
  const SkeletonUtils = await import(blobJS(conThree('skelSrc')));
  return {loader: new GLTFLoader(), SkeletonUtils};
}
const J = window.JUEGO;
const $ = id => document.getElementById(id);
const sinMov = matchMedia('(prefers-reduced-motion: reduce)').matches;

// ---------- motor ----------
const lienzo = $('lienzo3d');
const render = new THREE.WebGLRenderer({canvas: lienzo, antialias: true, powerPreference: 'high-performance'});
render.setPixelRatio(Math.min(2, devicePixelRatio || 1));
render.shadowMap.enabled = true;
render.shadowMap.type = THREE.PCFSoftShadowMap;
render.toneMapping = THREE.ACESFilmicToneMapping;
render.toneMappingExposure = 1.0;
render.outputColorSpace = THREE.SRGBColorSpace;
const escena = new THREE.Scene();
escena.background = new THREE.Color('#cfd3d6');
escena.fog = new THREE.Fog('#cfd3d6', 30, 70);
const cam = new THREE.PerspectiveCamera(70, 1, 0.05, 120);
cam.rotation.order = 'YXZ';

// Reflejos suaves: una sala simple con paneles de luz, horneada en un mapa de entorno.
{
  const s = new THREE.Scene(), caja = new THREE.BoxGeometry(1, 1, 1);
  const sala = new THREE.Mesh(caja, new THREE.MeshBasicMaterial({color: '#6b6f73', side: THREE.BackSide}));
  sala.scale.set(20, 6, 16); sala.position.y = 3; s.add(sala);
  const luz = new THREE.MeshBasicMaterial({color: new THREE.Color(4, 4, 4)});
  for (let x = -6; x <= 6; x += 4) for (let z = -4; z <= 4; z += 4) { const p = new THREE.Mesh(caja, luz); p.scale.set(1.2, 0.05, 0.6); p.position.set(x, 5.9, z); s.add(p); }
  const ventana = new THREE.Mesh(caja, new THREE.MeshBasicMaterial({color: new THREE.Color(2.2, 2.3, 2.4)}));
  ventana.scale.set(18, 3, 0.1); ventana.position.set(0, 3, -7.9); s.add(ventana);
  const pm = new THREE.PMREMGenerator(render);
  escena.environment = pm.fromScene(s, 0.03).texture;
  escena.environmentIntensity = 0.55;
}

// ---------- texturas hechas con canvas ----------
function textura(w, h, pintar, rx = 1, ry = 1, color = true) {
  const c = document.createElement('canvas'); c.width = w; c.height = h;
  pintar(c.getContext('2d'), w, h);
  const t = new THREE.CanvasTexture(c);
  if (color) t.colorSpace = THREE.SRGBColorSpace;
  t.wrapS = t.wrapT = THREE.RepeatWrapping; t.repeat.set(rx, ry);
  t.anisotropy = render.capabilities.getMaxAnisotropy();
  return t;
}
const azar = (() => { let s = 7; return () => (s = (s * 16807) % 2147483647) / 2147483647; })();
function ruido(g, w, h, n, a, colores) {
  for (let i = 0; i < n; i++) { g.fillStyle = colores[(azar() * colores.length) | 0]; g.globalAlpha = a * azar(); g.fillRect(azar() * w, azar() * h, 1 + azar() * 2, 1 + azar() * 2); }
  g.globalAlpha = 1;
}
const texAlfombra = textura(512, 512, (g, w, h) => {
  g.fillStyle = '#5b6168'; g.fillRect(0, 0, w, h);
  ruido(g, w, h, 60000, 0.5, ['#4a5057', '#6b7178', '#545a61', '#3f444a']);
  for (let i = 0; i < 2; i++) for (let j = 0; j < 2; j++) {           // losetas de alfombra de 50 cm, con la veta alternada
    g.save(); g.beginPath(); g.rect(i * 256, j * 256, 256, 256); g.clip();
    g.strokeStyle = 'rgba(0,0,0,.08)';
    for (let k = 0; k < 256; k += 4) { g.beginPath(); if ((i + j) % 2) { g.moveTo(i * 256 + k, j * 256); g.lineTo(i * 256 + k, j * 256 + 256); } else { g.moveTo(i * 256, j * 256 + k); g.lineTo(i * 256 + 256, j * 256 + k); } g.stroke(); }
    g.restore();
  }
  g.strokeStyle = 'rgba(0,0,0,.25)'; g.lineWidth = 2; g.strokeRect(0, 0, 256, 256); g.strokeRect(256, 256, 256, 256); g.strokeRect(0, 256, 256, 256); g.strokeRect(256, 0, 256, 256);
}, 9, 7);
const texPared = textura(256, 256, (g, w, h) => { g.fillStyle = '#e9e6df'; g.fillRect(0, 0, w, h); ruido(g, w, h, 9000, 0.12, ['#d8d4cc', '#f5f3ee']); }, 6, 2);
const texTecho = textura(256, 256, (g, w, h) => {
  g.fillStyle = '#efefec'; g.fillRect(0, 0, w, h); ruido(g, w, h, 14000, 0.35, ['#d9d9d4', '#c9c9c3', '#fafaf8']);
  g.strokeStyle = '#bfc1c2'; g.lineWidth = 6; g.strokeRect(0, 0, w, h);
}, 30, 24);
const texMadera = textura(512, 256, (g, w, h) => {
  g.fillStyle = '#b48a5e'; g.fillRect(0, 0, w, h);
  for (let y = 0; y < h; y += 2) { g.strokeStyle = `rgba(${90 + azar() * 40},${55 + azar() * 25},${30 + azar() * 15},${0.12 + azar() * 0.18})`; g.beginPath(); g.moveTo(0, y); for (let x = 0; x <= w; x += 32) g.lineTo(x, y + Math.sin(x / 70 + y / 9) * 3); g.stroke(); }
}, 1, 1);
const texConcreto = textura(256, 256, (g, w, h) => { g.fillStyle = '#9fa3a4'; g.fillRect(0, 0, w, h); ruido(g, w, h, 20000, 0.4, ['#8a8e8f', '#b3b6b7', '#7c8081']); }, 2, 2);

// ---------- materiales ----------
const M = {
  alfombra: new THREE.MeshStandardMaterial({map: texAlfombra, roughness: 0.95}),
  pared: new THREE.MeshStandardMaterial({map: texPared, roughness: 0.9}),
  techo: new THREE.MeshStandardMaterial({map: texTecho, roughness: 0.95}),
  madera: new THREE.MeshStandardMaterial({map: texMadera, roughness: 0.55}),
  blanco: new THREE.MeshStandardMaterial({color: '#f1f1ee', roughness: 0.5}),
  metal: new THREE.MeshStandardMaterial({color: '#b9bcbf', roughness: 0.35, metalness: 0.85}),
  aluminio: new THREE.MeshStandardMaterial({color: '#8d9296', roughness: 0.4, metalness: 0.8}),
  negro: new THREE.MeshStandardMaterial({color: '#1c1e20', roughness: 0.55}),
  plastico: new THREE.MeshStandardMaterial({color: '#2a2d30', roughness: 0.6}),
  tela: new THREE.MeshStandardMaterial({color: '#2f3a44', roughness: 1}),
  vidrio: new THREE.MeshPhysicalMaterial({color: '#dfeef0', roughness: 0.05, metalness: 0, transmission: 0, transparent: true, opacity: 0.16, depthWrite: false}),
  concreto: new THREE.MeshStandardMaterial({map: texConcreto, roughness: 0.9}),
  maceta: new THREE.MeshStandardMaterial({color: '#e6e1d8', roughness: 0.7}),
  hoja: new THREE.MeshStandardMaterial({color: '#3d6b35', roughness: 0.8, side: THREE.DoubleSide}),
  rojo: new THREE.MeshStandardMaterial({color: '#c8201d', roughness: 0.35, metalness: 0.2}),
  panelLuz: new THREE.MeshStandardMaterial({color: '#ffffff', emissive: '#fffaf0', emissiveIntensity: 2.2}),
  rack: new THREE.MeshStandardMaterial({color: '#141618', roughness: 0.45, metalness: 0.6})
};

// ---------- utilidades de construcción ----------
const solidos = [];           // cajas de colisión en el plano XZ
const interactivos = [];      // mallas que se pueden usar con E
const caja = (w, h, d) => new THREE.BoxGeometry(w, h, d);
function poner(geo, mat, x, y, z, padre = escena, sombra = true) {
  const m = new THREE.Mesh(geo, mat); m.position.set(x, y, z);
  m.castShadow = sombra; m.receiveShadow = true; padre.add(m); return m;
}
function solido(x1, z1, x2, z2) { solidos.push({x1: Math.min(x1, x2), z1: Math.min(z1, z2), x2: Math.max(x1, x2), z2: Math.max(z1, z2)}); }
function usable(obj, clave) { obj.traverse(o => { if (o.isMesh) { o.userData.clave = clave; interactivos.push(o); } }); }
function grupo(x, z, rot = 0, padre = escena) { const g = new THREE.Group(); g.position.set(x, 0, z); g.rotation.y = rot; padre.add(g); return g; }
function cartel(w, h, pintar, px = 256) {
  const t = textura(px, Math.round(px * h / w), pintar);
  t.wrapS = t.wrapT = THREE.ClampToEdgeWrapping;
  return new THREE.Mesh(new THREE.PlaneGeometry(w, h), new THREE.MeshStandardMaterial({map: t, roughness: 0.6}));
}
function texto(g, txt, x, y, tam, color, peso = 700, alin = 'center') { g.fillStyle = color; g.font = `${peso} ${tam}px system-ui, sans-serif`; g.textAlign = alin; g.textBaseline = 'middle'; g.fillText(txt, x, y); }

// Medidas de la oficina (en metros): x de -9 a 9, z de -7 a 7, altura 2.9
const AN = 9, FO = 7, ALTO = 2.9;

// ---------- piso, techo, paredes ----------
poner(new THREE.PlaneGeometry(AN * 2, FO * 2).rotateX(-Math.PI / 2), M.alfombra, 0, 0, 0, escena, false);
const techo = poner(new THREE.PlaneGeometry(AN * 2, FO * 2).rotateX(Math.PI / 2), M.techo, 0, ALTO, 0, escena, false);
function pared(x1, z1, x2, z2, y1 = 0, y2 = ALTO, mat = M.pared, grosor = 0.12) {
  const largo = Math.hypot(x2 - x1, z2 - z1), m = poner(caja(largo, y2 - y1, grosor), mat, (x1 + x2) / 2, (y1 + y2) / 2, (z1 + z2) / 2);
  m.rotation.y = -Math.atan2(z2 - z1, x2 - x1);
  if (y1 < 1.5) solido(x1 - (x1 === x2 ? grosor / 2 : 0), z1 - (z1 === z2 ? grosor / 2 : 0), x2 + (x1 === x2 ? grosor / 2 : 0), z2 + (z1 === z2 ? grosor / 2 : 0));
  return m;
}
// Pared norte: ventanal hacia Lima (antepecho, vidrio y parteluces)
pared(-AN, -FO, AN, -FO, 0, 0.85);
pared(-AN, -FO, AN, -FO, 2.55, ALTO);
for (let x = -AN; x <= AN + 0.01; x += 1.8) poner(caja(0.08, 1.7, 0.14), M.aluminio, x, 1.7, -FO);
poner(caja(AN * 2, 0.06, 0.16), M.aluminio, 0, 0.88, -FO); poner(caja(AN * 2, 0.06, 0.16), M.aluminio, 0, 2.52, -FO);
poner(caja(AN * 2, 1.64, 0.02), M.vidrio, 0, 1.7, -FO, escena, false);
// Las otras paredes
pared(-AN, -FO, -AN, FO); pared(AN, -FO, AN, FO);
pared(-AN, FO, -1.6, FO); pared(-0.4, FO, AN, FO); pared(-1.6, FO, -0.4, FO, 2.2, ALTO);
// zócalo
for (const [x, z, w, d] of [[0, FO - 0.07, AN * 2, 0.02], [-AN + 0.07, 0, 0.02, FO * 2], [AN - 0.07, 0, 0.02, FO * 2]]) poner(caja(w, 0.1, d), M.plastico, x, 0.05, z, escena, false);

// Vista de Lima por la ventana: cielo gris "panza de burro", edificios y cerros
{
  const t = textura(2048, 640, (g, w, h) => {
    const cielo = g.createLinearGradient(0, 0, 0, h); cielo.addColorStop(0, '#b9bec2'); cielo.addColorStop(0.7, '#d9dcdc'); cielo.addColorStop(1, '#e4e2dc');
    g.fillStyle = cielo; g.fillRect(0, 0, w, h);
    g.fillStyle = '#a59a8c'; g.beginPath(); g.moveTo(0, h * 0.62);
    for (let x = 0; x <= w; x += 40) g.lineTo(x, h * (0.5 + 0.1 * Math.sin(x / 190) + 0.05 * Math.sin(x / 57)));
    g.lineTo(w, h); g.lineTo(0, h); g.fill();
    for (let capa = 0; capa < 3; capa++) {
      let x = -20;
      while (x < w) {
        const bw = 40 + azar() * 110, bh = h * (0.18 + azar() * (0.25 + capa * 0.12)), y = h - bh;
        const tono = 150 + capa * 25 + azar() * 40 - capa * 50;
        g.fillStyle = `rgb(${tono + 8},${tono + 4},${tono})`; g.fillRect(x, y, bw, bh);
        g.fillStyle = `rgba(40,50,60,${0.25 + capa * 0.12})`;
        for (let fy = y + 8; fy < h - 6; fy += 12) for (let fx = x + 5; fx < x + bw - 6; fx += 10) if (azar() > 0.15) g.fillRect(fx, fy, 6, 7);
        x += bw + azar() * 12;
      }
    }
  });
  t.wrapS = t.wrapT = THREE.ClampToEdgeWrapping;
  const vista = new THREE.Mesh(new THREE.PlaneGeometry(46, 14), new THREE.MeshBasicMaterial({map: t, fog: false}));
  vista.position.set(0, 1.0, -FO - 9); escena.add(vista);
}

// ---------- luces ----------
const hemi = new THREE.HemisphereLight('#f2f4f5', '#6d6a64', 0.9); escena.add(hemi);
const sol = new THREE.DirectionalLight('#eef1f3', 1.3);   // luz difusa del cielo que entra por el ventanal (norte)
sol.position.set(-3, 7, -14); sol.target.position.set(1, 0, 1); escena.add(sol, sol.target);
sol.castShadow = true; sol.shadow.mapSize.set(2048, 2048); sol.shadow.bias = -0.0004; sol.shadow.normalBias = 0.03; sol.shadow.radius = 4;
Object.assign(sol.shadow.camera, {left: -12, right: 12, top: 12, bottom: -12, near: 1, far: 40});
const lucesTecho = [], paneles = [];
for (let x = -6; x <= 6; x += 3) for (let z = -4.5; z <= 4.5; z += 3) {
  const p = poner(caja(0.6, 0.03, 1.2), M.panelLuz, x, ALTO - 0.015, z, escena, false); paneles.push(p);
  if ((x / 3 + z / 3) % 2 === 0 || true) { if (Math.abs(x) % 6 === 0 && Math.abs(z - 1.5) % 6 === 0) { const l = new THREE.PointLight('#fff6e8', 9, 9, 1.6); l.position.set(x, ALTO - 0.3, z); escena.add(l); lucesTecho.push(l); } }
}
// Luces de emergencia (dos faros sobre la salida y en el pasillo): solo se encienden si se va la luz
const emergencias = [];
function luzEmergencia(x, y, z, rotY) {
  const g = grupo(x, z, rotY);
  poner(caja(0.34, 0.12, 0.1), M.blanco, 0, y, 0, g);
  const foco1 = poner(new THREE.CylinderGeometry(0.035, 0.05, 0.08, 12).rotateX(Math.PI / 2), M.blanco, -0.11, y - 0.07, 0.07, g);
  const foco2 = foco1.clone(); foco2.position.x = 0.11; g.add(foco2);
  const led = poner(new THREE.SphereGeometry(0.01, 8, 8), new THREE.MeshBasicMaterial({color: '#29d04a'}), 0.12, y + 0.02, 0.051, g, false);
  const l = new THREE.SpotLight('#fffbe6', 0, 16, 0.9, 0.6, 1.4); l.position.set(0, y - 0.1, 0.1); l.target.position.set(0, 0, 4); g.add(l, l.target);
  emergencias.push({l, led});
}
luzEmergencia(-1, 2.55, FO - 0.08, Math.PI);
luzEmergencia(-AN + 0.08, 2.55, -1, Math.PI / 2);
luzEmergencia(AN - 0.08, 2.55, 0, -Math.PI / 2);

// ---------- mobiliario ----------
const pantallas = [];
function pantallaTex(tipo) {
  return textura(512, 300, (g, w, h) => {
    g.fillStyle = tipo === 'yo' ? '#0f4a5e' : '#f4f6f7'; g.fillRect(0, 0, w, h);
    if (tipo === 'yo') {
      g.fillStyle = '#ff2e7e'; g.beginPath(); g.arc(380, 90, 40, 0, 7); g.fill();
      g.fillStyle = '#0c3141'; g.beginPath(); g.moveTo(0, 230); g.lineTo(120, 120); g.lineTo(220, 200); g.lineTo(330, 100); g.lineTo(512, 220); g.lineTo(512, 300); g.lineTo(0, 300); g.fill();
      texto(g, 'Andes Data', 256, 150, 34, '#e3f3f8'); texto(g, 'Pulsa E para iniciar sesión', 256, 196, 20, '#cdeef7', 500);
      return;
    }
    g.fillStyle = '#1b7a9a'; g.fillRect(0, 0, w, 22);
    if (tipo === 'tabla') { g.strokeStyle = '#d0d5d8'; for (let y = 40; y < h; y += 16) { g.beginPath(); g.moveTo(10, y); g.lineTo(w - 10, y); g.stroke(); } for (let x = 10; x < w; x += 80) { g.beginPath(); g.moveTo(x, 34); g.lineTo(x, h - 8); g.stroke(); } g.fillStyle = '#6b7178'; for (let y = 46; y < h - 10; y += 16) for (let x = 16; x < w - 60; x += 80) g.fillRect(x, y, 20 + azar() * 40, 5); }
    else { g.fillStyle = '#ffffff'; g.fillRect(20, 40, w - 40, h - 60); const c = ['#1b7a9a', '#ff2e7e', '#ffb44d', '#4fd69c']; for (let i = 0; i < 9; i++) { g.fillStyle = c[i % 4]; const bh = 30 + azar() * 160; g.fillRect(50 + i * 48, h - 30 - bh, 30, bh); } }
  });
}
function silla(x, z, rot, color = M.tela, padre = escena) {
  const g = grupo(x, z, rot, padre);
  poner(caja(0.48, 0.08, 0.46), color, 0, 0.47, 0, g);
  poner(caja(0.46, 0.55, 0.06), color, 0, 0.82, 0.24, g).rotation.x = -0.1;
  poner(new THREE.CylinderGeometry(0.025, 0.025, 0.36, 10), M.metal, 0, 0.27, 0, g);
  for (let i = 0; i < 5; i++) { const pata = poner(caja(0.04, 0.03, 0.3), M.plastico, Math.sin(i * 1.2566) * 0.14, 0.07, Math.cos(i * 1.2566) * 0.14, g); pata.rotation.y = i * 1.2566; poner(new THREE.SphereGeometry(0.03, 8, 6), M.negro, Math.sin(i * 1.2566) * 0.28, 0.03, Math.cos(i * 1.2566) * 0.28, g); }
  for (const s of [-1, 1]) poner(caja(0.05, 0.04, 0.3), M.plastico, s * 0.26, 0.66, 0.02, g);
  return g;
}
// escritorio con monitor, teclado y silla. La persona se sienta del lado +z local.
function escritorio(x, z, rot, tipo = 'tabla', conSilla = true) {
  const g = grupo(x, z, rot);
  poner(caja(1.4, 0.03, 0.75), M.madera, 0, 0.74, 0, g);
  for (const s of [-1, 1]) poner(caja(0.04, 0.72, 0.68), M.metal, s * 0.66, 0.37, 0, g);
  poner(caja(1.3, 0.35, 0.02), M.blanco, 0, 0.5, -0.33, g);
  poner(caja(1.4, 0.38, 0.02), new THREE.MeshStandardMaterial({color: '#7b8a8f', roughness: 1}), 0, 0.94, -0.385, g); // separador de tela
  // monitor
  const mon = new THREE.Group(); mon.position.set(0, 0.755, -0.18); g.add(mon);
  poner(caja(0.22, 0.015, 0.16), M.plastico, 0, 0.008, 0, mon);
  poner(caja(0.04, 0.28, 0.03), M.plastico, 0, 0.15, -0.02, mon);
  poner(caja(0.6, 0.36, 0.03), M.negro, 0, 0.42, 0, mon);
  const pan = new THREE.Mesh(new THREE.PlaneGeometry(0.565, 0.325), new THREE.MeshStandardMaterial({map: pantallaTex(tipo), emissive: '#ffffff', emissiveMap: null, emissiveIntensity: 0.0, roughness: 0.25}));
  pan.material.emissiveMap = pan.material.map; pan.material.emissiveIntensity = 0.9;
  pan.position.set(0, 0.425, 0.016); mon.add(pan); pantallas.push(pan);
  poner(caja(0.44, 0.02, 0.14), M.plastico, 0, 0.765, 0.12, g);   // teclado
  poner(caja(0.06, 0.02, 0.1), M.plastico, 0.32, 0.765, 0.13, g); // mouse
  poner(new THREE.CylinderGeometry(0.04, 0.035, 0.1, 14), new THREE.MeshStandardMaterial({color: ['#ffffff', '#1b7a9a', '#ff2e7e'][(azar() * 3) | 0], roughness: 0.4}), -0.5, 0.8, 0.1, g); // taza
  if (azar() > 0.4) poner(caja(0.22, 0.03, 0.3), M.blanco, -0.38, 0.77, -0.05, g).rotation.y = 0.2;            // papeles
  if (conSilla) silla(0, 0.6, 0, M.tela, g);
  const c = Math.cos(rot), s = Math.sin(rot);
  const ex = Math.abs(c) * 0.7 + Math.abs(s) * 0.4, ez = Math.abs(s) * 0.7 + Math.abs(c) * 0.4;
  solido(x - ex, z - ez, x + ex, z + ez);
  return {g, mon, pan};
}
// grupo de escritorios: dos filas enfrentadas
const fila1z = -1.2, fila2z = -2.0;
const miEscritorio = escritorio(0, fila1z, 0, 'yo');
usable(miEscritorio.mon, 'pc');
escritorio(-1.45, fila1z, 0, 'tabla'); escritorio(1.45, fila1z, 0, 'grafico');
escritorio(-1.45, fila2z, Math.PI, 'grafico'); escritorio(0, fila2z, Math.PI, 'tabla'); escritorio(1.45, fila2z, Math.PI, 'tabla');
// escritorios de Carla (junto a la ventana) y Diego
escritorio(-5.5, -5.4, Math.PI, 'grafico'); escritorio(5.2, -4.8, Math.PI, 'tabla');
escritorio(-4.5, 1.8, 0, 'tabla'); escritorio(-3.05, 1.8, 0, 'grafico');

// columnas estructurales con letrero de zona segura (como en las oficinas de Lima)
const columnas = [[-3.2, -1.6], [3.4, 1.4]];
function senalZonaSegura(w, h) {
  return cartel(w, h, (g, W, H) => {
    g.fillStyle = '#0a8f3c'; g.fillRect(0, 0, W, H); g.strokeStyle = '#fff'; g.lineWidth = 6; g.strokeRect(8, 8, W - 16, H - 16);
    texto(g, 'ZONA SEGURA', W / 2, H * 0.3, W * 0.12, '#fff', 800); texto(g, 'EN CASO DE SISMO', W / 2, H * 0.48, W * 0.085, '#fff', 700);
    g.strokeStyle = '#fff'; g.lineWidth = 5; g.strokeRect(W * 0.35, H * 0.6, W * 0.3, H * 0.28); texto(g, 'SZ', W / 2, H * 0.74, W * 0.12, '#fff', 900);
  });
}
for (const [x, z] of columnas) {
  poner(caja(0.55, ALTO, 0.55), M.pared, x, ALTO / 2, z); solido(x - 0.3, z - 0.3, x + 0.3, z + 0.3);
  for (const [dx, dz, r] of [[0, 0.281, 0], [0, -0.281, Math.PI], [0.281, 0, Math.PI / 2], [-0.281, 0, -Math.PI / 2]]) {
    const s = senalZonaSegura(0.4, 0.4); s.position.set(x + dx, 1.75, z + dz); s.rotation.y = r; escena.add(s);
  }
}

// cuarto de servidores (esquina sureste) con tabique de vidrio
const SRV = {x1: 6.0, z1: 3.0};
pared(SRV.x1, SRV.z1, AN, SRV.z1);
poner(caja(0.06, ALTO, 0.06), M.aluminio, SRV.x1, ALTO / 2, SRV.z1);
const vidrioSrv = poner(caja(0.03, ALTO - 0.1, FO - SRV.z1 - 1.2), M.vidrio, SRV.x1, ALTO / 2, (SRV.z1 + 1.2 + FO) / 2, escena, false);
solido(SRV.x1 - 0.05, SRV.z1 + 1.2, SRV.x1 + 0.05, FO);
poner(caja(0.06, 0.06, FO - SRV.z1), M.aluminio, SRV.x1, ALTO - 0.05, (SRV.z1 + FO) / 2);
poner(caja(0.06, 2.1, 0.06), M.aluminio, SRV.x1, 1.05, SRV.z1 + 1.2);
{ const puerta = poner(caja(0.9, 2.08, 0.03), M.vidrio, SRV.x1 + 0.42, 1.04, SRV.z1 + 0.3, escena, false); puerta.rotation.y = -1.2; }
{
  const s = cartel(0.5, 0.16, (g, W, H) => { g.fillStyle = '#1c1e20'; g.fillRect(0, 0, W, H); texto(g, 'CUARTO DE SERVIDORES', W / 2, H / 2, H * 0.36, '#e9e6df'); }, 512);
  s.position.set(SRV.x1 - 0.04, 2.3, SRV.z1 + 0.6); s.rotation.y = -Math.PI / 2; escena.add(s);
}
// rack con servidores y luces
const leds = [];
const rack = grupo(8.3, 5.4, -Math.PI / 2);
poner(caja(0.62, 2.0, 0.9), M.rack, 0, 1.0, 0, rack);
  poner(caja(0.58, 1.9, 0.01), new THREE.MeshStandardMaterial({color: '#3a3f44', roughness: 0.5, metalness: 0.6}), 0, 1.0, 0.452, rack, false);
for (let i = 0; i < 9; i++) {
  const y = 0.25 + i * 0.19;
  poner(caja(0.56, 0.15, 0.02), new THREE.MeshStandardMaterial({color: '#2a2d30', roughness: 0.5, metalness: 0.5}), 0, y, 0.455, rack);
  for (let k = 0; k < 4; k++) { const l = poner(new THREE.BoxGeometry(0.018, 0.012, 0.01), new THREE.MeshBasicMaterial({color: '#28d05a'}), -0.22 + k * 0.03, y + 0.03, 0.466, rack, false); leds.push({l, fase: azar() * 6, i}); }
}
const servidor = new THREE.Group(); rack.add(servidor);
const pantallaSrv = poner(new THREE.PlaneGeometry(0.22, 0.1), new THREE.MeshBasicMaterial({color: '#0c2f1c'}), 0.14, 1.3, 0.467, servidor, false);
usable(rack, 'servidor');
solido(7.85, 4.95, 8.75, 5.85);
// router de internet sobre una repisa
const router = grupo(6.6, 6.75, Math.PI);
poner(caja(0.7, 0.03, 0.3), M.madera, 0, 1.2, 0, router);
poner(caja(0.3, 0.05, 0.2), M.blanco, 0, 1.245, 0, router);
for (const s of [-1, 1]) poner(new THREE.CylinderGeometry(0.008, 0.008, 0.18, 6), M.negro, s * 0.12, 1.36, -0.08, router);
const ledsRouter = [0, 1, 2, 3].map(i => poner(new THREE.SphereGeometry(0.007, 8, 8), new THREE.MeshBasicMaterial({color: '#28d05a'}), -0.09 + i * 0.06, 1.25, 0.101, router, false));
usable(router, 'router');
// UPS
const ups = grupo(7.3, 6.55, Math.PI);
poner(caja(0.25, 0.45, 0.55), M.negro, 0, 0.225, 0, ups);
const ledUps = poner(new THREE.PlaneGeometry(0.08, 0.04), new THREE.MeshBasicMaterial({color: '#28d05a'}), 0, 0.38, 0.276, ups, false);
solido(7.1, 6.2, 7.5, 6.85);
// aire acondicionado del cuarto
poner(caja(0.9, 0.3, 0.22), M.blanco, 7.5, 2.4, FO - 0.2);

// kitchenette (oeste)
poner(caja(0.6, 0.9, 3.2), M.blanco, -AN + 0.36, 0.45, 4.6); poner(caja(0.64, 0.04, 3.24), M.concreto, -AN + 0.36, 0.92, 4.6);
solido(-AN, 3.0, -AN + 0.7, 6.2);
const cafetera = grupo(-AN + 0.38, 4.0, Math.PI / 2);
poner(caja(0.3, 0.38, 0.32), M.negro, 0, 1.13, 0, cafetera); poner(caja(0.24, 0.06, 0.06), M.metal, 0, 1.2, 0.17, cafetera);
usable(cafetera, 'cafe');
const bidon = grupo(-AN + 0.4, 6.55, Math.PI / 2);
poner(caja(0.32, 0.95, 0.32), M.blanco, 0, 0.475, 0, bidon);
poner(new THREE.CylinderGeometry(0.14, 0.14, 0.45, 20), new THREE.MeshPhysicalMaterial({color: '#79b8e6', roughness: 0.1, transparent: true, opacity: 0.55}), 0, 1.18, 0, bidon);
usable(bidon, 'agua'); solido(-AN, 6.3, -AN + 0.6, 6.8);
poner(caja(0.7, 1.8, 0.65), M.metal, -AN + 0.4, 0.9, 2.5); solido(-AN, 2.15, -AN + 0.75, 2.85); // refri

// sala de espera: sofá y plantas
function planta(x, z, alto = 1.1) {
  const g = grupo(x, z);
  poner(new THREE.CylinderGeometry(0.2, 0.16, 0.4, 18), M.maceta, 0, 0.2, 0, g);
  for (let i = 0; i < 14; i++) {
    const h = poner(new THREE.PlaneGeometry(0.16, 0.5 + azar() * 0.3), M.hoja, 0, 0.4 + alto * 0.4, 0, g);
    h.rotation.set(-0.5 - azar() * 0.6, i * 0.45, 0); h.position.set(Math.sin(i * 0.45) * 0.12, 0.6 + azar() * alto * 0.4, Math.cos(i * 0.45) * 0.12);
  }
  solido(x - 0.22, z - 0.22, x + 0.22, z + 0.22); return g;
}
const plantas = [planta(-8.5, -6.4), planta(8.4, -6.4), planta(-2.3, 6.5), planta(5.5, 2.5)];
let sofaSimple; { const sofa = sofaSimple = grupo(-5.2, 6.4, Math.PI); poner(caja(2.0, 0.42, 0.8), new THREE.MeshStandardMaterial({color: '#3c4a57', roughness: 1}), 0, 0.21, 0, sofa); poner(caja(2.0, 0.5, 0.18), new THREE.MeshStandardMaterial({color: '#3c4a57', roughness: 1}), 0, 0.62, 0.33, sofa); solido(-6.25, 5.95, -4.15, 6.85); }

// pizarra con el avance (pared sur)
const pizarraCanvas = document.createElement('canvas'); pizarraCanvas.width = 1024; pizarraCanvas.height = 512;
const pizarraTex = new THREE.CanvasTexture(pizarraCanvas); pizarraTex.colorSpace = THREE.SRGBColorSpace;
const pizarra = poner(new THREE.PlaneGeometry(2.2, 1.1), new THREE.MeshStandardMaterial({map: pizarraTex, roughness: 0.25}), 2.5, 1.55, FO - 0.075, escena, false);
pizarra.rotation.y = Math.PI; poner(caja(2.28, 1.18, 0.03), M.aluminio, 2.5, 1.55, FO - 0.06);
usable(pizarra, 'pizarra');
function pintarPizarra() {
  const g = pizarraCanvas.getContext('2d'), w = 1024, h = 512, casos = J.casos(), hechos = casos.filter(c => J.est(c.id).hecho).length;
  g.fillStyle = '#fbfbf9'; g.fillRect(0, 0, w, h);
  g.font = '600 46px "Comic Sans MS", "Segoe Print", cursive'; g.fillStyle = '#1b4f9c'; g.textAlign = 'left'; g.fillText('Casos del primer bloque', 50, 80);
  casos.forEach((c, i) => { const ok = J.est(c.id).hecho; g.fillStyle = ok ? '#178a3a' : '#333'; g.font = '500 32px "Comic Sans MS", "Segoe Print", cursive'; g.fillText(`${ok ? '✔' : '☐'}  ${c.id}. ${c.titulo}`, 60, 150 + i * 58); });
  g.fillStyle = '#c8201d'; g.font = '600 34px "Comic Sans MS", cursive'; g.fillText(`${hechos} de ${casos.length}`, 820, 80);
  g.fillStyle = '#555'; g.font = '400 24px "Comic Sans MS", cursive'; g.fillText('Simulacro nacional: revisar rutas de evacuación', 50, 470);
  pizarraTex.needsUpdate = true;
}
// reloj de pared (hora real)
const relojCanvas = document.createElement('canvas'); relojCanvas.width = relojCanvas.height = 256;
const relojTex = new THREE.CanvasTexture(relojCanvas); relojTex.colorSpace = THREE.SRGBColorSpace;
{ const r = poner(new THREE.CircleGeometry(0.22, 40), new THREE.MeshStandardMaterial({map: relojTex, roughness: 0.3}), AN - 0.07, 2.2, -2.5, escena, false); r.rotation.y = -Math.PI / 2; }
function pintarReloj() {
  const g = relojCanvas.getContext('2d'), d = new Date(), c = 128;
  g.fillStyle = '#fff'; g.beginPath(); g.arc(c, c, 126, 0, 7); g.fill(); g.lineWidth = 10; g.strokeStyle = '#222'; g.stroke();
  for (let i = 0; i < 12; i++) { const a = i * Math.PI / 6; g.lineWidth = 6; g.beginPath(); g.moveTo(c + Math.sin(a) * 100, c - Math.cos(a) * 100); g.lineTo(c + Math.sin(a) * 114, c - Math.cos(a) * 114); g.stroke(); }
  const aguja = (a, l, w, col) => { g.strokeStyle = col; g.lineWidth = w; g.lineCap = 'round'; g.beginPath(); g.moveTo(c, c); g.lineTo(c + Math.sin(a) * l, c - Math.cos(a) * l); g.stroke(); };
  aguja((d.getHours() % 12 + d.getMinutes() / 60) * Math.PI / 6, 60, 9, '#222'); aguja(d.getMinutes() * Math.PI / 30, 92, 6, '#222'); aguja(d.getSeconds() * Math.PI / 30, 100, 2, '#c8201d');
  relojTex.needsUpdate = true;
}
// plano de evacuación, extintor y letrero de salida
{
  const plano = cartel(0.6, 0.42, (g, W, H) => {
    g.fillStyle = '#fff'; g.fillRect(0, 0, W, H); g.fillStyle = '#0a8f3c'; g.fillRect(0, 0, W, 40); texto(g, 'PLANO DE EVACUACIÓN', W / 2, 20, 22, '#fff', 800);
    g.strokeStyle = '#333'; g.lineWidth = 3; g.strokeRect(30, 60, W - 60, H - 90);
    g.strokeStyle = '#0a8f3c'; g.lineWidth = 6; g.setLineDash([14, 8]); g.beginPath(); g.moveTo(W * 0.7, 110); g.lineTo(W * 0.45, 200); g.lineTo(W * 0.45, H - 32); g.stroke(); g.setLineDash([]);
    g.fillStyle = '#c8201d'; g.beginPath(); g.arc(W * 0.7, 110, 9, 0, 7); g.fill(); texto(g, 'Usted está aquí', W * 0.7, 140, 16, '#c8201d', 600);
    g.fillStyle = '#0a8f3c'; g.fillRect(W * 0.38, H - 46, 70, 22); texto(g, 'SALIDA', W * 0.38 + 35, H - 35, 14, '#fff', 800);
  }, 512);
  plano.position.set(-0.4 + 1.8, 1.5, FO - 0.07); plano.rotation.y = Math.PI; escena.add(plano);
  const salida = cartel(0.6, 0.22, (g, W, H) => { g.fillStyle = '#0a8f3c'; g.fillRect(0, 0, W, H); texto(g, 'SALIDA', W * 0.42, H / 2, H * 0.55, '#fff', 900); g.fillStyle = '#fff'; g.beginPath(); g.moveTo(W * 0.8, H * 0.25); g.lineTo(W * 0.92, H * 0.5); g.lineTo(W * 0.8, H * 0.75); g.fill(); }, 512);
  salida.position.set(-1, 2.38, FO - 0.075); salida.rotation.y = Math.PI; escena.add(salida);
  for (const [x, z, r] of [[-AN + 0.07, -3, Math.PI / 2], [AN - 0.07, -3, -Math.PI / 2], [-AN + 0.07, 1.6, Math.PI / 2]]) {
    const s = cartel(0.5, 0.18, (g, W, H) => { g.fillStyle = '#0a8f3c'; g.fillRect(0, 0, W, H); texto(g, 'RUTA DE EVACUACIÓN', W / 2, H / 2, H * 0.32, '#fff', 800); }, 512);
    s.position.set(x, 2.2, z); s.rotation.y = r; escena.add(s);
  }
  // puerta de salida
  poner(caja(1.2, 2.18, 0.06), new THREE.MeshStandardMaterial({color: '#6e5a47', roughness: 0.6}), -1, 1.09, FO);
  poner(caja(0.25, 0.03, 0.06), M.metal, -0.6, 1.05, FO - 0.06);
  // extintor
  const ext = grupo(0.2, FO - 0.18);
  poner(new THREE.CylinderGeometry(0.08, 0.08, 0.5, 18), M.rojo, 0, 0.65, 0, ext); poner(new THREE.CylinderGeometry(0.03, 0.04, 0.08, 10), M.negro, 0, 0.94, 0, ext);
  const se = cartel(0.22, 0.3, (g, W, H) => { g.fillStyle = '#c8201d'; g.fillRect(0, 0, W, H); texto(g, 'EXTINTOR', W / 2, H * 0.85, W * 0.15, '#fff', 800); g.fillStyle = '#fff'; g.fillRect(W * 0.42, H * 0.2, W * 0.16, H * 0.48); }, 256);
  se.position.set(0.2, 1.35, FO - 0.075); se.rotation.y = Math.PI; escena.add(se);
  // alarma (sirena) sobre la puerta
  const sirena = poner(new THREE.CylinderGeometry(0.07, 0.07, 0.08, 16).rotateX(Math.PI / 2), M.rojo, -2.0, 2.45, FO - 0.1); sirena.userData.sirena = true;
}
// tacho, impresora
{ const imp = grupo(4.6, 0.2); poner(caja(0.6, 0.75, 0.55), M.blanco, 0, 0.375, 0, imp); poner(caja(0.6, 0.35, 0.55), new THREE.MeshStandardMaterial({color: '#d8d9d6', roughness: 0.5}), 0, 0.93, 0, imp); solido(4.3, -0.08, 4.9, 0.48); }

// ---------- personas ----------
const personas = {};
function persona(clave, x, z, rot, {piel, pelo, camisa, pantalon = '#2b3038', pelolargo = false, sentado = false}) {
  const g = grupo(x, z, rot), mP = new THREE.MeshStandardMaterial({color: piel, roughness: 0.6}), mC = new THREE.MeshStandardMaterial({color: camisa, roughness: 0.85});
  const mPa = new THREE.MeshStandardMaterial({color: pantalon, roughness: 0.9}), mPe = new THREE.MeshStandardMaterial({color: pelo, roughness: 0.8});
  const cuerpo = new THREE.Group(); g.add(cuerpo);
  const cadera = sentado ? 0.5 : 0.95;
  for (const s of [-1, 1]) {
    if (sentado) { poner(new THREE.CapsuleGeometry(0.075, 0.38, 6, 12).rotateX(Math.PI / 2), mPa, s * 0.1, 0.5, -0.2, cuerpo); poner(new THREE.CapsuleGeometry(0.065, 0.36, 6, 12), mPa, s * 0.1, 0.25, -0.42, cuerpo); }
    else poner(new THREE.CapsuleGeometry(0.075, 0.78, 6, 12), mPa, s * 0.1, 0.48, 0, cuerpo);
    poner(caja(0.11, 0.07, 0.26), M.negro, s * 0.1, 0.035, sentado ? -0.47 : -0.04, cuerpo);
  }
  const torso = poner(new THREE.CapsuleGeometry(0.19, 0.42, 8, 16), mC, 0, cadera + 0.32, 0, cuerpo); torso.scale.z = 0.7;
  const brazos = [];
  for (const s of [-1, 1]) {
    const hombro = new THREE.Group(); hombro.position.set(s * 0.25, cadera + 0.55, 0); cuerpo.add(hombro);
    poner(new THREE.CapsuleGeometry(0.06, 0.42, 6, 10), mC, 0, -0.24, 0, hombro); poner(new THREE.SphereGeometry(0.055, 12, 10), mP, 0, -0.5, 0, hombro);
    hombro.rotation.z = s * 0.06; if (sentado) hombro.rotation.x = -0.9; brazos.push(hombro);
  }
  const cabeza = new THREE.Group(); cabeza.position.set(0, cadera + 0.8, 0); cuerpo.add(cabeza);
  poner(new THREE.CylinderGeometry(0.05, 0.06, 0.1, 12), mP, 0, -0.06, 0, cabeza);
  const cr = poner(new THREE.SphereGeometry(0.115, 24, 18), mP, 0, 0.08, 0, cabeza); cr.scale.set(0.92, 1.1, 1);
  const pe = poner(new THREE.SphereGeometry(0.124, 24, 18, 0, Math.PI * 2, 0, Math.PI * 0.42), mPe, 0, 0.105, 0.014, cabeza); pe.scale.set(0.96, 1.1, 1.06);
  const nuca = poner(new THREE.SphereGeometry(0.12, 20, 14, Math.PI * 0.15, Math.PI * 0.7, 0, Math.PI * 0.7), mPe, 0, 0.08, 0.015, cabeza); nuca.rotation.y = Math.PI; nuca.scale.set(0.97, 1.08, 1.04);
  poner(new THREE.ConeGeometry(0.018, 0.04, 8).rotateX(-Math.PI / 2), mP, 0, 0.065, -0.118, cabeza, false);
  for (const s of [-1, 1]) poner(new THREE.SphereGeometry(0.02, 10, 8), mP, s * 0.108, 0.075, 0, cabeza, false);
  if (pelolargo) { const p2 = poner(caja(0.24, 0.3, 0.1), mPe, 0, -0.02, 0.08, cabeza); p2.geometry = new THREE.CapsuleGeometry(0.1, 0.16, 6, 12); p2.scale.set(1.15, 1, 0.55); }
  const ojo = new THREE.MeshStandardMaterial({color: '#1a1410', roughness: 0.3});
  const blanco = new THREE.MeshStandardMaterial({color: '#f4f1ec', roughness: 0.3});
  for (const s of [-1, 1]) { poner(new THREE.SphereGeometry(0.017, 12, 10), blanco, s * 0.04, 0.095, -0.1, cabeza, false); poner(new THREE.SphereGeometry(0.009, 10, 8), ojo, s * 0.04, 0.095, -0.115, cabeza, false); poner(caja(0.035, 0.006, 0.01), mPe, s * 0.042, 0.122, -0.108, cabeza, false); }
  poner(caja(0.05, 0.008, 0.01), new THREE.MeshStandardMaterial({color: '#7a3d35'}), 0, 0.03, -0.108, cabeza, false);
  const p = {g, cuerpo, cabeza, brazos, sentado, base: rot, fase: azar() * 6, clave};
  usable(g, clave); personas[clave] = p;
  if (!sentado) solido(x - 0.3, z - 0.3, x + 0.3, z + 0.3);
  return p;
}
// Las personas miran hacia -z local; rot = PI las hace mirar hacia +z.
persona('carla', -5.5, -4.55, Math.PI, {piel: '#c99572', pelo: '#2a1a10', camisa: '#b8325f', pantalon: '#24262b', pelolargo: true});
persona('diego', 5.2, -3.95, Math.PI, {piel: '#a8724c', pelo: '#140e0a', camisa: '#2c6f86', pantalon: '#3a3f47'});
persona('rosa', -1.45, fila2z - 0.55, Math.PI, {piel: '#b98563', pelo: '#3a2416', camisa: '#d9d4c7', pelolargo: true, sentado: true});
persona('luis', 1.45, fila2z - 0.55, Math.PI, {piel: '#8d5a3b', pelo: '#120c08', camisa: '#465a3a', sentado: true});
persona('ana', -3.05, 2.35, 0, {piel: '#d8ab86', pelo: '#5a3a22', camisa: '#6a4c8c', pelolargo: true, sentado: true});
// los sentados miran a su monitor: ajustamos posición
personas.rosa.g.position.z = fila2z - 0.7; personas.luis.g.position.z = fila2z - 0.7; personas.ana.g.position.z = 2.5;

// ---------- jugador y controles ----------
const yo = {x: -1, z: 5.6, giro: 0, cabeceo: 0, alto: 1.62, agachado: false, vel: 2.6};
const teclas = {};
let bloqueado = false;   // si el ratón está capturado
const hayDialogo = () => !!document.querySelector('.dialogo:not([hidden])');
const activo = () => J.enOficina() && !hayDialogo();
lienzo.addEventListener('click', () => {
  if (!activo() || J.charlando()) return;
  if (!bloqueado) lienzo.requestPointerLock?.();
  else if (apuntado) usar(apuntado);
});
$('entrar3d').addEventListener('click', () => { if (activo()) lienzo.requestPointerLock?.(); });
document.addEventListener('pointerlockchange', () => { bloqueado = document.pointerLockElement === lienzo; pintarCapa(); });
document.addEventListener('mousemove', e => {
  if (!bloqueado) return;
  yo.giro -= e.movementX * 0.0022; yo.cabeceo = Math.max(-1.35, Math.min(1.35, yo.cabeceo - e.movementY * 0.0022));
});
const soltarRaton = () => { if (document.pointerLockElement) document.exitPointerLock(); };
document.addEventListener('keydown', e => {
  if (!J.enOficina() || hayDialogo() || e.target.tagName === 'INPUT' || e.target.tagName === 'TEXTAREA') return;
  const k = e.key.toLowerCase();
  if (J.charlando()) { if (k === 'enter' || k === ' ' || k === 'e') { e.preventDefault(); J.avanzarCharla(); } return; }
  if (['w', 'a', 's', 'd', 'arrowup', 'arrowdown', 'arrowleft', 'arrowright', 'shift'].includes(k)) { teclas[k] = true; e.preventDefault(); }
  if (k === 'c' || k === 'control') { yo.agachado = !yo.agachado; e.preventDefault(); }
  if ((k === 'e' || k === 'enter') && apuntado) { e.preventDefault(); usar(apuntado); }
});
document.addEventListener('keyup', e => { delete teclas[e.key.toLowerCase()]; });
addEventListener('blur', () => { for (const k in teclas) delete teclas[k]; });

const R = 0.28;
function choca(x, z) {
  if (x < -AN + R || x > AN - R || z < -FO + R || z > FO - R) return true;
  return solidos.some(b => x > b.x1 - R && x < b.x2 + R && z > b.z1 - R && z < b.z2 + R);
}
function caminar(dt) {
  let f = 0, l = 0;
  if (teclas.w || teclas.arrowup) f += 1; if (teclas.s || teclas.arrowdown) f -= 1;
  if (teclas.a) l -= 1; if (teclas.d) l += 1;
  if (teclas.arrowleft) yo.giro += dt * 2.2; if (teclas.arrowright) yo.giro -= dt * 2.2;
  if (!f && !l) return false;
  const n = Math.hypot(f, l), v = (yo.agachado ? 1.2 : teclas.shift ? 4.2 : yo.vel) * dt / n;
  const dx = (-Math.sin(yo.giro) * f + Math.cos(yo.giro) * l) * v, dz = (-Math.cos(yo.giro) * f - Math.sin(yo.giro) * l) * v;
  if (!choca(yo.x + dx, yo.z)) yo.x += dx;
  if (!choca(yo.x, yo.z + dz)) yo.z += dz;
  return true;
}

// ---------- puntos de interés (para "Ir directo" y la flecha guía) ----------
const LUGARES = {
  carla: {x: -5.5, z: -3.4, mira: [-5.5, -4.55]},
  diego: {x: 5.2, z: -2.8, mira: [5.2, -3.95]},
  pc: {x: 0, z: -0.25, mira: [0, -1.5]},
  servidor: {x: 6.75, z: 5.1, mira: [8.3, 5.4]},
  router: {x: 6.6, z: 5.6, mira: [6.6, 6.75]},
  zona: {x: -3.2, z: -0.9, mira: [-3.2, -1.6]},
  salida: {x: -1, z: 6.3, mira: [-1, 7]},
  cafe: {x: -7.9, z: 4.0, mira: [-8.6, 4.0]}
};
const NOMBRES = Object.assign({rosa: 'saludar a Rosa', luis: 'saludar a Luis', ana: 'saludar a Ana', agua: 'servirme agua', servidor: 'revisar el servidor', router: 'revisar el router de internet'}, J.NOMBRES);
let fundido = false;
function irDirecto(k) {
  if (k === 'servidor' && guia === 'router') k = 'router';
  const L = LUGARES[k]; if (!L || fundido || J.charlando() || !activo()) return;
  fundido = true; const f = $('fundido'); f.classList.add('si');
  setTimeout(() => {
    yo.x = L.x; yo.z = L.z; yo.agachado = false;
    yo.giro = Math.atan2(-(L.mira[0] - L.x), -(L.mira[1] - L.z)); yo.cabeceo = k === 'pc' ? -0.35 : -0.05;
    f.classList.remove('si'); fundido = false;
  }, sinMov ? 50 : 380);
}
document.querySelectorAll('[data-ir]').forEach(b => b.addEventListener('click', () => irDirecto(b.dataset.ir)));

// ---------- apuntar y usar ----------
const rayo = new THREE.Raycaster(); rayo.far = 2.6;
let apuntado = null;
function mirar() {
  rayo.setFromCamera({x: 0, y: 0}, cam);
  const h = rayo.intersectObjects(interactivos, false)[0];
  apuntado = h ? h.object.userData.clave : null;
  // también vale estar cerca y de frente, para que no haya que apuntar con precisión
  if (!apuntado) {
    let mejor = null, md = 1.7;
    for (const [k, L] of Object.entries(LUGARES)) {
      if (!['carla', 'diego', 'pc', 'servidor', 'router', 'cafe'].includes(k)) continue;
      const [mx, mz] = L.mira, d = Math.hypot(mx - yo.x, mz - yo.z);
      const ang = Math.atan2(-(mx - yo.x), -(mz - yo.z)), dif = Math.abs(Math.atan2(Math.sin(ang - yo.giro), Math.cos(ang - yo.giro)));
      if (d < md && dif < 0.6) { md = d; mejor = k; }
    }
    apuntado = mejor;
  }
  const c = $('cerca');
  const txt = apuntado && !J.charlando() ? textoUso(apuntado) : '';
  c.hidden = !txt; if (txt) c.innerHTML = `<kbd>E</kbd> ${txt}`;
  $('mira').classList.toggle('sobre', !!txt);
}
function textoUso(k) { return NOMBRES[k] ? NOMBRES[k][0].toUpperCase() + NOMBRES[k].slice(1) : ''; }
function usar(k) {
  if (J.charlando()) return;
  if (k === 'rosa') return J.decir([['yo', 'Rosa está concentrada armando un reporte de ventas. Mejor no la interrumpo.']]);
  if (k === 'luis') return J.decir([['yo', 'Luis tiene puestos los audífonos. Está en una reunión por videollamada.']]);
  if (k === 'ana') return J.decir([['yo', '"¡Hola! Si necesitas algo de Excel, me avisas", me dice Ana con una sonrisa.']]);
  if (k === 'agua') return J.decir([['yo', 'Un vaso de agua del bidón. Hay que hidratarse.']]);
  if (incidente(k)) return;
  if (k === 'pc') soltarRaton();
  J.interactuar(k);
}

// ---------- sonido (sintetizado, sin archivos) ----------
let audio = null, silencio = localStorage.getItem('analisista-sonido') === 'no';
const sonidoCtx = () => { if (!audio) { try { audio = new AudioContext(); } catch (e) {} } if (audio && audio.state === 'suspended') audio.resume(); return audio; };
function pitido(f = 1000, dur = 0.15, vol = 0.05, tipo = 'square', cuando = 0) {
  const a = sonidoCtx(); if (!a || silencio) return;
  const o = a.createOscillator(), g = a.createGain(); o.type = tipo; o.frequency.value = f; g.gain.value = vol;
  g.gain.setTargetAtTime(0, a.currentTime + cuando + dur, 0.02); o.connect(g).connect(a.destination); o.start(a.currentTime + cuando); o.stop(a.currentTime + cuando + dur + 0.1);
}
function ruidoGrave(seg, vol = 0.35) {
  const a = sonidoCtx(); if (!a || silencio) return;
  const n = a.sampleRate * seg, b = a.createBuffer(1, n, a.sampleRate), d = b.getChannelData(0);
  let ult = 0; for (let i = 0; i < n; i++) { ult = (ult + 0.02 * (Math.random() * 2 - 1)) / 1.02; d[i] = ult * 3.5 * Math.min(1, i / (a.sampleRate * 1.5), (n - i) / (a.sampleRate * 3)); }
  const s = a.createBufferSource(), f = a.createBiquadFilter(), g = a.createGain(); s.buffer = b; f.type = 'lowpass'; f.frequency.value = 140; g.gain.value = vol;
  s.connect(f).connect(g).connect(a.destination); s.start();
}
let sirenaOsc = null;
function sirena(on) {
  const a = sonidoCtx(); if (!a) return;
  if (on && !sirenaOsc && !silencio) {
    const o = a.createOscillator(), lfo = a.createOscillator(), lg = a.createGain(), g = a.createGain();
    o.type = 'sawtooth'; o.frequency.value = 850; lfo.frequency.value = 0.45; lg.gain.value = 320; g.gain.value = 0.035;
    lfo.connect(lg).connect(o.frequency); o.connect(g).connect(a.destination); o.start(); lfo.start(); sirenaOsc = [o, lfo];
  } else if (!on && sirenaOsc) { sirenaOsc.forEach(o => o.stop()); sirenaOsc = null; }
}
const btnSon = $('btnSonido');
const pintarSon = () => { btnSon.textContent = silencio ? 'Sonido: no' : 'Sonido: sí'; btnSon.setAttribute('aria-pressed', String(!silencio)); };
btnSon.addEventListener('click', () => { silencio = !silencio; localStorage.setItem('analisista-sonido', silencio ? 'no' : 'si'); if (silencio) sirena(false); pintarSon(); });
pintarSon();

// ---------- incidentes reales de una oficina en Lima ----------
// Cada uno ocurre una sola vez, al empezar un caso, para que no abrume.
// estado: 0 = no ha pasado, 1 = está pasando, 2 = resuelto
const INC = () => (J.E().inc ||= {});
let banner = null, tBanner = null;
function avisoIncidente(titulo, texto, tipo = 'alerta') {
  const b = $('incidente'); b.className = 'incidente ' + tipo; b.innerHTML = `<b>${titulo}</b><span>${texto}</span>`; b.hidden = false; banner = titulo;
}
function quitarAviso() { $('incidente').hidden = true; banner = null; }
function objetivoExtra(t) { window.OBJ_EXTRA = t; J.actualizarObjetivo(); }

let luzOn = 1, luzMeta = 1, parpadeo = 0, temblor = 0, sismoFase = 0, guia = null;
function apagon(si) {
  luzMeta = si ? 0 : 1;
  emergencias.forEach(e => { e.l.intensity = si ? 14 : 0; e.led.material.color.set(si ? '#ffb000' : '#29d04a'); });
  ledUps.material.color.set(si ? '#ffb000' : '#28d05a');
  if (si) { for (let i = 0; i < 6; i++) pitido(1150, 0.18, 0.03, 'square', i * 2.2); }
}
function aplicarLuz(dt) {
  luzOn += (luzMeta - luzOn) * Math.min(1, dt * (luzMeta ? 2.5 : 12));
  let v = luzOn;
  if (parpadeo > 0) { parpadeo -= dt; v *= Math.random() > 0.35 ? 1 : 0.15; }
  lucesTecho.forEach(l => l.intensity = 9 * v);
  M.panelLuz.emissiveIntensity = 2.2 * v;
  hemi.intensity = 0.25 + 0.65 * v;
  sol.intensity = 0.75 + 0.55 * v;   // la luz del día sigue entrando por la ventana
  render.toneMappingExposure = 0.85 + 0.15 * v;
}

function servidorCaido(si) {
  leds.forEach(o => o.l.material.color.set(si && o.i % 3 === 0 ? '#e0281f' : '#28d05a'));
  pantallaSrv.material.color.set(si ? '#5a0b0b' : '#0c2f1c');
  window.SERVIDOR_CAIDO = si;
}
function internetCaido(si) {
  ledsRouter.forEach((l, i) => l.material.color.set(si && i > 0 ? (i === 3 ? '#e0281f' : '#ffb000') : '#28d05a'));
  window.SIN_INTERNET = si; J.pintarRed?.();
}

const n = () => J.nombre();
// Se llama cada vez que el jugador vuelve a la oficina (después de la narración del caso)
function alEntrar() {
  const c = J.pendiente(); if (!c) return;
  const inc = INC(), s = J.est(c.id);
  // Restaura un incidente que quedó a medias (por ejemplo si se recargó la página)
  if (inc.internet === 1) internetCaido(true);
  if (inc.servidor === 1) servidorCaido(true);
  if (c.id === 2 && !inc.internet) cuandoLibre(empezarInternet, 2500);
  if (c.id === 4 && !inc.servidor) cuandoLibre(empezarServidor, 2500);
  if (c.id === 5 && !inc.sismo && !s.ticket) cuandoLibre(empezarSismo, sinMov ? 2000 : 7000);
  retomar();
}
// espera a que no haya una conversación ni una ventana abierta, y a que estés en la oficina
function cuandoLibre(fn, espera) {
  setTimeout(function intento() { if (J.enOficina() && !J.charlando() && !hayDialogo()) fn(); else setTimeout(intento, 1500); }, espera);
}
function retomar() {
  const inc = INC();
  if (inc.internet === 1) { objetivoExtra('Reiniciar el router de internet en el cuarto de servidores'); avisoIncidente('Sin internet en la oficina', 'El router se colgó. Ve al cuarto de servidores (esquina del fondo, con vidrio) y reinícialo.'); guia = 'router'; }
  else if (inc.servidor === 1) { objetivoExtra('Revisar el servidor de archivos en el cuarto de servidores'); avisoIncidente('Servidor de archivos caído', 'Nadie puede abrir los datos. Ve al cuarto de servidores y revisa el rack.'); guia = 'servidor'; }
  else if (!sismoFase) { objetivoExtra(null); guia = null; quitarAviso(); }
}
// Llamado por el script principal cuando Carla entrega un ticket
function alRecibirTicket(id) {
  const inc = INC();
  if (id === 3 && !inc.luz) cuandoLibre(empezarApagon, sinMov ? 800 : 3500);
}

function empezarInternet() {
  const inc = INC(); if (inc.internet || !J.enOficina()) return;
  inc.internet = 1; J.guardar(); internetCaido(true); pitido(520, 0.25, 0.04, 'sine');
  J.decir([
    ['diego', `¡${n()}! ¿A ti también se te cayó el internet? Toda la oficina está sin conexión.`],
    ['diego', 'Ya llamé al proveedor y dicen que su red está bien. Seguro es nuestro router, que se cuelga cuando hace calor en el cuarto.'],
    ['diego', '¿Me ayudas? Ve al cuarto de servidores, en la esquina del fondo a la derecha, y reinicia el router. Está en la repisa, tiene luces naranjas.']
  ], retomar);
}
function empezarServidor() {
  const inc = INC(); if (inc.servidor || !J.enOficina()) return;
  inc.servidor = 1; J.guardar(); servidorCaido(true);
  J.decir([
    ['diego', `${n()}, tenemos un problema: el servidor de archivos no responde y ahí están los datos de todos los casos.`],
    ['diego', 'Anoche hubo una variación de voltaje y el servicio de archivos no volvió a arrancar. Pasa seguido después de un corte.'],
    ['diego', 'Ve al cuarto de servidores y revisa el rack: las luces rojas te dicen dónde está la falla. Luego me cuentas.']
  ], retomar);
}
let reparando = false;
function incidente(k) {
  const inc = INC();
  if (k === 'router' && inc.internet === 1 && !reparando) {
    reparando = true; soltarRaton();
    avisoIncidente('Reiniciando el router…', 'Lo apago, cuento hasta 10 y lo vuelvo a prender. Las luces van a parpadear.', 'trabajo');
    let i = 0; const t = setInterval(() => { ledsRouter.forEach((l, j) => l.material.color.set((i + j) % 2 ? '#ffb000' : '#222')); i++; }, 300);
    setTimeout(() => {
      clearInterval(t); internetCaido(false); inc.internet = 2; reparando = false; J.bono('internet', 15); J.guardar(); pitido(880, 0.12, 0.04, 'sine'); pitido(1320, 0.18, 0.04, 'sine', 0.14);
      avisoIncidente('¡Volvió el internet!', 'Reiniciaste el router. +15 puntos por ayudar al equipo.', 'ok'); setTimeout(quitarAviso, 5000);
      objetivoExtra(null); guia = null;
      J.decir([['diego', '¡Volvió! Gracias. Eso es parte del trabajo real: a veces el problema no son los datos sino la infraestructura.'], ['diego', 'Ahora sí, habla con Carla, que tiene tu siguiente caso.']]);
    }, sinMov ? 800 : 4200);
    return true;
  }
  if (k === 'servidor' && inc.servidor === 1 && !reparando) {
    reparando = true; soltarRaton();
    avisoIncidente('Reiniciando el servicio de archivos…', 'La pantallita del rack dice "SRV-DATOS: servicio detenido". Lo vuelvo a iniciar.', 'trabajo');
    setTimeout(() => {
      servidorCaido(false); inc.servidor = 2; reparando = false; J.bono('servidor', 15); J.guardar(); pitido(660, 0.12, 0.04, 'sine'); pitido(990, 0.2, 0.04, 'sine', 0.14);
      avisoIncidente('Servidor en línea', 'Las luces están en verde y los datos ya se pueden abrir. +15 puntos.', 'ok'); setTimeout(quitarAviso, 5000);
      objetivoExtra(null); guia = null;
      J.decir([['yo', 'Listo: luces verdes. El servidor de archivos está funcionando otra vez.'], ['yo', 'Ahora sí puedo hablar con Carla y trabajar con los datos.']]);
    }, sinMov ? 800 : 5000);
    return true;
  }
  if (k === 'servidor' && inc.servidor !== 1) { J.decir([['yo', 'El rack está con todas sus luces en verde. Se escucha el ventilador y el aire acondicionado del cuarto.']]); return true; }
  if (k === 'router' && inc.internet !== 1) { J.decir([['yo', 'El router tiene sus cuatro luces en verde. Hay internet.']]); return true; }
  if (k === 'pc' && inc.servidor === 1) { J.decir([['yo', 'Sin el servidor de archivos no tengo los datos del caso. Primero lo reviso en el cuarto de servidores.']]); return true; }
  if (sismoFase === 1 && k !== 'zona') { J.decir([['yo', '¡Primero mi seguridad! Me agacho, me cubro y me sujeto.']]); return true; }
  return false;
}

function empezarApagon() {
  const inc = INC(); if (inc.luz || !J.enOficina()) return;
  inc.luz = 1; J.guardar(); parpadeo = 0.6; setTimeout(() => apagon(true), 600);
  avisoIncidente('Se fue la luz', 'Las luces de emergencia se encendieron. Las computadoras siguen prendidas gracias al UPS (la batería de respaldo).');
  setTimeout(() => J.decir([
    ['carla', '¡Uy, se fue la luz! Tranquilos, nadie se mueva bruscamente.'],
    ['carla', 'Las computadoras están conectadas al UPS, así que no se apagan. Guarden su trabajo por si acaso.'],
    ['carla', 'El edificio tiene grupo electrógeno; en unos segundos debería encenderse solo.']
  ], () => setTimeout(() => {
    ruidoGrave(4, 0.2); parpadeo = 1.2;
    setTimeout(() => {
      apagon(false); inc.luz = 2; J.bono('luz', 10); J.guardar();
      avisoIncidente('Volvió la luz', 'Arrancó el grupo electrógeno. Mantuviste la calma: +10 puntos.', 'ok'); setTimeout(quitarAviso, 5000);
    }, 1200);
  }, sinMov ? 300 : 2500)), 1500);
}

// SISMO: agáchate, cúbrete y sujétate; luego evacúa por la ruta señalizada.
let tSismo = 0, protegido = 0, inicioSismo = 0;
function empezarSismo() {
  const inc = INC(); if (inc.sismo) return;
  inc.sismo = 1; J.guardar(); sismoFase = 1; tSismo = 0; protegido = 0; inicioSismo = performance.now();
  sirena(true); setTimeout(() => sirena(false), 4000);
  ruidoGrave(18, 0.45); parpadeo = 2;
  setTimeout(() => { if (sismoFase === 1) apagon(true); }, 4500);
  objetivoExtra('¡Sismo! Agáchate (tecla C) junto a una columna con letrero "Zona segura" o bajo tu escritorio');
  avisoIncidente('¡SISMO!', 'Agáchate, cúbrete y sujétate. Aléjate de las ventanas. Ve a la columna con letrero verde "Zona segura" (la flecha te guía) o agáchate con la tecla C.', 'sismo');
  guia = 'zona';
}
function sismoTick(dt) {
  if (sismoFase !== 1) return;
  const antesT = tSismo;
  tSismo = (performance.now() - inicioSismo) / 1000;   // reloj real: dura lo mismo aunque la PC vaya lenta
  temblor = tSismo < 2 ? tSismo / 2 * 0.7 : tSismo < 12 ? 0.7 + Math.sin(tSismo * 1.7) * 0.25 : Math.max(0, 0.7 * (16 - tSismo) / 4);
  const cercaZona = columnas.some(([x, z]) => Math.hypot(x - yo.x, z - yo.z) < 1.4);
  const cercaMesa = Math.hypot(yo.x, yo.z - fila1z) < 1.6 || Math.hypot(yo.x + 1.45, yo.z - fila1z) < 1.2 || Math.hypot(yo.x - 1.45, yo.z - fila1z) < 1.2;
  if ((cercaZona || cercaMesa) && yo.agachado) protegido += tSismo - antesT;
  if (tSismo > 16) {
    sismoFase = 2; temblor = 0; sirena(true);
    const bien = protegido > 2;
    objetivoExtra('Evacuar con calma por la puerta de SALIDA (sigue los letreros verdes)');
    avisoIncidente('Terminó el movimiento', `${bien ? '¡Bien hecho, te protegiste!' : 'Ya pasó. La próxima vez, agáchate en una zona segura apenas empiece.'} Ahora evacúa caminando, sin correr, hacia la puerta de SALIDA.`, 'alerta');
    guia = 'salida'; yo.agachado = false;
    J.decir([['carla', '¡Todos a evacuar! Sin correr, sin empujar y sin usar el ascensor. Vamos por la escalera al punto de reunión.'], ['carla', `${n()}, sígueme. La salida está al fondo, donde está el letrero verde.`]]);
    protegidoFinal = bien;
  }
}
let protegidoFinal = false;
function sismoEvacuar() {
  if (sismoFase !== 2 || Math.hypot(yo.x + 1, yo.z - FO) > 1.4) return;
  sismoFase = 3; sirena(false); soltarRaton();
  const f = $('fundido'); f.classList.add('si', 'texto');
  f.innerHTML = '<div><b>Punto de reunión</b><p>Afuera, en la explanada. Carla pasa lista: todos están bien.<br>La brigada revisa el edificio antes de volver a entrar.<br><small>Dato real: el Perú está en el Cinturón de Fuego del Pacífico. Por eso se hacen simulacros nacionales cada año.</small></p></div>';
  setTimeout(() => {
    apagon(false); yo.x = -1; yo.z = 5.6; yo.giro = 0; yo.cabeceo = 0;
    f.classList.remove('si', 'texto'); f.innerHTML = '';
    const inc = INC(); inc.sismo = 2; sismoFase = 0; J.bono('sismo', protegidoFinal ? 25 : 10); J.guardar();
    avisoIncidente('Sismo superado', `La brigada dio el visto bueno para volver. +${protegidoFinal ? 25 : 10} puntos por actuar con seguridad.`, 'ok'); setTimeout(quitarAviso, 6000);
    objetivoExtra(null); guia = null;
    J.decir([['carla', `Ya revisaron el edificio y podemos volver. ${protegidoFinal ? `${n()}, te vi agachado en la zona segura: así se hace.` : 'Recuerden: al primer movimiento, agacharse, cubrirse y sujetarse.'}`], ['carla', 'Bueno, de vuelta al trabajo. Ven, que tengo tu último caso del bloque.']]);
  }, sinMov ? 1500 : 6500);
}

// ---------- capa de ayuda (HUD) ----------
function pintarCapa() {
  const ver = activo() && !bloqueado && !J.charlando();
  $('entrar3d').hidden = !ver;
}
// flecha que apunta al objetivo
function pintarFlecha() {
  const c = J.pendiente(), s = c ? J.est(c.id) : null;
  let k = guia;
  if (!k && c) k = s.ticket ? 'pc' : 'carla';
  const f = $('flecha');
  if (!k || J.charlando()) { f.hidden = true; return; }
  const L = LUGARES[k], dx = L.mira[0] - yo.x, dz = L.mira[1] - yo.z, d = Math.hypot(dx, dz);
  if (k !== 'zona' && d < 1.8) { f.hidden = true; return; }
  const ang = Math.atan2(-dx, -dz) - yo.giro;
  f.hidden = false; f.style.setProperty('--a', `${-ang}rad`);
  $('flechaTxt').textContent = `${{carla: 'Carla', diego: 'Diego', pc: 'Mi computadora', servidor: 'Servidor', router: 'Router', zona: 'Zona segura', salida: 'Salida'}[k]} · ${d.toFixed(0)} m`;
}

// ---------- bucle ----------
const cabecera = document.querySelector('header');
function ajustar() {
  const v = $('vistaOficina'), alto = Math.round(cabecera.getBoundingClientRect().bottom) + 'px';
  if (v.style.getPropertyValue('--alto-cab') !== alto) v.style.setProperty('--alto-cab', alto);
  const r = lienzo.getBoundingClientRect(); if (!r.width) return;
  render.setSize(r.width, r.height, false); cam.aspect = r.width / r.height; cam.updateProjectionMatrix();
}
addEventListener('resize', ajustar);
new ResizeObserver(ajustar).observe(cabecera);
let antes = performance.now(), paso = 0, ultReloj = 0;
function bucle(t) {
  requestAnimationFrame(bucle);
  const dt = Math.min(0.05, (t - antes) / 1000); antes = t;
  if (!J.enOficina()) return;
  if (lienzo.width < 10) ajustar();
  const mueve = activo() && !J.charlando() && !fundido && sismoFase !== 3 ? caminar(dt) : false;
  if (mueve) paso += dt * (teclas.shift ? 11 : 8);
  yo.alto += ((yo.agachado ? 0.95 : 1.62) - yo.alto) * Math.min(1, dt * 10);
  sismoTick(dt); sismoEvacuar(); aplicarLuz(dt);
  const sx = temblor ? (Math.random() - 0.5) * temblor * 0.09 : 0, sy = temblor ? (Math.random() - 0.5) * temblor * 0.05 : 0;
  cam.position.set(yo.x + sx, yo.alto + (mueve ? Math.sin(paso) * 0.035 : 0) + sy, yo.z);
  cam.rotation.set(yo.cabeceo + (temblor ? (Math.random() - 0.5) * temblor * 0.03 : 0), yo.giro, temblor ? Math.sin(t / 90) * temblor * 0.02 : 0);
  // personas: respiran y miran hacia ti cuando estás cerca
  for (const p of Object.values(personas)) {
    p.cuerpo.position.y = Math.sin(t / 900 + p.fase) * 0.006;
    const wp = p.g.position, d = Math.hypot(yo.x - wp.x, yo.z - wp.z);
    let meta = 0;
    if (d < 4 && !p.sentado) { const a = Math.atan2(-(yo.x - wp.x), -(yo.z - wp.z)) - p.g.rotation.y; meta = Math.max(-1, Math.min(1, Math.atan2(Math.sin(a), Math.cos(a)))); }
    p.cabeza.rotation.y += (meta - p.cabeza.rotation.y) * Math.min(1, dt * 4);
    if (p.huesoCabeza) { const h = p.huesoCabeza; h.hueso.quaternion.copy(h.base).multiply(_q1.setFromAxisAngle(h.eje, p.cabeza.rotation.y * 0.8)); }
    if (p.sentado) p.brazos.forEach((b, i) => b.rotation.x = -0.9 + Math.sin(t / 110 + i * 2 + p.fase) * 0.03);
    if (temblor) p.g.position.x += (Math.random() - 0.5) * temblor * 0.004;
  }
  if (temblor) { plantas.forEach((g, i) => g.rotation.z = Math.sin(t / 120 + i) * temblor * 0.06); pantallas.forEach((m, i) => m.parent.rotation.z = Math.sin(t / 80 + i) * temblor * 0.02); }
  leds.forEach(o => { if (!(window.SERVIDOR_CAIDO && o.i % 3 === 0)) o.l.visible = Math.sin(t / 90 + o.fase * 10) > -0.6; else o.l.visible = Math.sin(t / 250) > 0; });
  if (t - ultReloj > 1000) { pintarReloj(); ultReloj = t; }
  mirar(); pintarFlecha(); pintarCapa();
  render.render(escena, cam);
}

// ---------- modelos 3D realistas (Poly Haven, licencia CC0) ----------
// La oficina aparece al instante con formas simples; los modelos reales se cargan después y las reemplazan.
async function cargarModelos() {
  const datos = JSON.parse(document.getElementById('modelosSrc').textContent || '{}');
  if (!Object.keys(datos).length) return;
  const {loader, SkeletonUtils} = await cargadorGLTF(), cache = {};
  const modelo = async n => {
    if (!datos[n]) return null;
    cache[n] ||= new Promise((ok, mal) => {
      const bin = atob(datos[n]), u8 = new Uint8Array(bin.length);
      for (let i = 0; i < bin.length; i++) u8[i] = bin.charCodeAt(i);
      loader.parse(u8.buffer, '', g => { g.scene.traverse(o => { if (o.isMesh) { o.castShadow = true; o.receiveShadow = true; } }); ok(g.scene); }, mal);
    });
    return SkeletonUtils.clone(await cache[n]);
  };
  // pone el modelo apoyado en el piso (o en y), centrado en x,z, con giro y escala opcional según su alto
  async function colocar(n, x, y, z, rot = 0, alto = 0, padre = escena) {
    const m = await modelo(n); if (!m) return null;
    const g = new THREE.Group(); g.add(m);
    let caja3 = new THREE.Box3().setFromObject(m);
    if (alto) { const s = alto / (caja3.max.y - caja3.min.y); m.scale.setScalar(s); caja3 = new THREE.Box3().setFromObject(m); }
    const c = caja3.getCenter(new THREE.Vector3());
    m.position.set(-c.x, -caja3.min.y, -c.z);
    g.position.set(x, y, z); g.rotation.y = rot; padre.add(g); return g;
  }
  try {
    for (const p of plantas) { p.children.forEach(c => c.visible = false); await colocar('potted_plant_02', 0, 0, 0, azar() * 6, 1.25, p); }
    if (await colocar('sofa_02', -5.2, 0, 6.45, Math.PI)) sofaSimple.visible = false;
    await colocar('modern_coffee_table_01', -5.2, 0, 5.35, 0);
    await colocar('modern_arm_chair_01', -6.75, 0, 5.2, Math.PI / 2);
    await colocar('modern_arm_chair_01', -3.65, 0, 5.2, -Math.PI / 2);
    solido(-5.8, 5.05, -4.6, 5.65); solido(-7.15, 4.8, -6.35, 5.6); solido(-4.05, 4.8, -3.25, 5.6);
    await colocar('drawer_cabinet', -AN + 0.3, 0, -3.6, Math.PI / 2); solido(-AN, -4.2, -AN + 0.55, -3.0);
    await colocar('drawer_cabinet', 6.6, 0, -6.7, 0); solido(6.0, -7, 7.2, -6.4);
    await colocar('steel_frame_shelves_01', AN - 0.3, 0, 3.75, -Math.PI / 2); solido(AN - 0.55, 3.15, AN, 4.35);
    await colocar('WetFloorSign_01', -7.7, 0, 3.4, 0.5);
    const alarma = await colocar('fire_alarm', -2.7, 1.45, FO - 0.08, Math.PI);
    await colocar('stationery_supplies', 0.45, 0.755, fila1z - 0.05, 0.3);
    await colocar('stationery_supplies', -5.1, 0.755, -5.35, 2.8);
    await colocar('stationery_supplies', 5.6, 0.755, -4.75, 3.4);
  } catch (e) { console.warn('No se pudieron cargar algunos modelos 3D:', e); }
  try { await vestirPersonas(modelo); window.PERSONAS_LISTAS = true; } catch (e) { console.warn('No se pudieron cargar las personas 3D:', e); }
}

// ---------- personas realistas (Quaternius, Universal Base Characters, CC0) ----------
// El cuerpo base viene sin ropa: la ropa se pinta según qué hueso mueve cada parte del cuerpo
// (torso y brazos = camisa, caderas y piernas = pantalón, pies = zapatos).
const ROPA = {
  camisa: ['spine_01', 'spine_02', 'spine_03', 'clavicle_l', 'clavicle_r', 'upperarm_l', 'upperarm_r', 'lowerarm_l', 'lowerarm_r'],
  pantalon: ['pelvis', 'thigh_l', 'thigh_r', 'calf_l', 'calf_r'],
  zapatos: ['foot_l', 'foot_r', 'ball_l', 'ball_r', 'ball_leaf_l', 'ball_leaf_r']
};
const PERSONAS = {
  carla: {cuerpo: 'persona_mujer', tono: [1.45, 1.3, 1.22], pelo: 'Hair_Long', colorPelo: '#4a3328', camisa: '#8c2f4f', pantalon: '#24262d', zapatos: '#141414', alto: 1.64},
  diego: {cuerpo: 'persona_hombre', tono: [1.12, 1.0, 0.94], pelo: 'Hair_SimpleParted', barba: true, colorPelo: '#2a211c', camisa: '#5d8fb0', pantalon: '#4b4a44', zapatos: '#2b1d14', alto: 1.74},
  rosa: {cuerpo: 'persona_mujer', tono: [1.3, 1.16, 1.08], pelo: 'Hair_Buns', colorPelo: '#3a2416', camisa: '#e6e0d2', pantalon: '#3b3f4a', zapatos: '#1a1a1a', alto: 1.58},
  luis: {cuerpo: 'persona_hombre', tono: [0.78, 0.7, 0.66], pelo: 'Hair_Buzzed', colorPelo: '#1a1410', camisa: '#465a3a', pantalon: '#2a2d35', zapatos: '#151515', alto: 1.7, mangaCorta: true},
  ana: {cuerpo: 'persona_mujer', tono: [1.55, 1.4, 1.32], pelo: 'Hair_Long', colorPelo: '#7a5232', camisa: '#6a4c8c', pantalon: '#2b2f3a', zapatos: '#2a1a12', alto: 1.6}
};
const _v1 = new THREE.Vector3(), _v2 = new THREE.Vector3(), _q1 = new THREE.Quaternion(), _q2 = new THREE.Quaternion();
// gira un hueso para que apunte (hacia su hijo) en la dirección dada, en coordenadas de la persona
function apuntar(raiz, hueso, hijo, dir) {
  raiz.updateMatrixWorld(true);
  const a = hueso.getWorldPosition(_v1), b = hijo.getWorldPosition(_v2);
  const actual = b.sub(a).normalize();
  const meta = new THREE.Vector3(...dir).normalize().applyQuaternion(raiz.getWorldQuaternion(_q2));
  const giro = new THREE.Quaternion().setFromUnitVectors(actual, meta);
  const mundo = hueso.getWorldQuaternion(new THREE.Quaternion()).premultiply(giro);
  const padre = hueso.parent.getWorldQuaternion(new THREE.Quaternion()).invert();
  hueso.quaternion.copy(padre.multiply(mundo));
}
function posar(raiz, H, sentado) {
  // la persona mira hacia +z dentro de "raiz"; x+ es su izquierda
  const P = (a, b, d) => H[a] && H[b] && apuntar(raiz, H[a], H[b], d);
  for (const [l, s] of [['l', 1], ['r', -1]]) {
    if (sentado) {
      P('upperarm_' + l, 'lowerarm_' + l, [s * 0.18, -0.85, 0.35]);
      P('lowerarm_' + l, 'hand_' + l, [-s * 0.15, -0.05, 1]);
      P('thigh_' + l, 'calf_' + l, [s * 0.12, -0.05, 1]);
      P('calf_' + l, 'foot_' + l, [s * 0.04, -1, 0.12]);
      P('foot_' + l, 'ball_' + l, [0, -0.2, 1]);
    } else {
      P('upperarm_' + l, 'lowerarm_' + l, [s * 0.16, -1, 0.02]);
      P('lowerarm_' + l, 'hand_' + l, [s * 0.05, -1, 0.18]);
      P('hand_' + l, 'middle_01_' + l, [s * 0.05, -1, 0.1]);
    }
  }
}
async function vestirPersonas(modelo) {
  for (const [clave, cfg] of Object.entries(PERSONAS)) {
    const p = personas[clave]; if (!p) continue;
    const m = await modelo(cfg.cuerpo); if (!m) continue;
    const pelo = await modelo('pelo_' + cfg.pelo), barba = cfg.barba ? await modelo('pelo_Hair_Beard') : null;
    const raiz = new THREE.Group(); raiz.rotation.y = Math.PI; raiz.add(m);   // el modelo mira a +z; la persona del juego mira a -z
    const H = {}; m.traverse(o => { if (o.isBone) H[o.name] = o; });
    // altura y piso
    let caja3 = new THREE.Box3().setFromObject(m);
    const esc = cfg.alto / (caja3.max.y - caja3.min.y); m.scale.multiplyScalar(esc);
    caja3 = new THREE.Box3().setFromObject(m); m.position.y -= caja3.min.y;
    // peinado pegado a la cabeza
    const cabeza = H.Head || H.head;
    for (const x of [pelo, barba]) if (x) {
      m.add(x); x.scale.setScalar(1); raiz.updateMatrixWorld(true);
      x.traverse(o => { if (o.isMesh) { o.material = o.material.clone(); o.material.color.set(cfg.colorPelo); o.castShadow = true; } });
      if (cabeza) cabeza.attach(x);
    }
    // piel y ropa
    m.traverse(o => {
      if (!o.isSkinnedMesh) return;
      o.castShadow = true; o.receiveShadow = true; o.frustumCulled = false;
      if (/Eyebrows/i.test(o.name)) { o.material = o.material.clone(); o.material.color.set(cfg.colorPelo); return; }
      if (!/Superhero|SuperHero/i.test(o.name + (o.material && o.material.name))) return;
      const mat = o.material = o.material.clone();
      mat.color.setRGB(...cfg.tono);   // multiplica la textura de piel: más de 1 aclara, menos de 1 oscurece
      mat.normalScale?.set(0.6, 0.6);
      const nombres = o.skeleton.bones.map(b => b.name), si = o.geometry.attributes.skinIndex, sw = o.geometry.attributes.skinWeight;
      const grupoDe = {}; for (const [g, lista] of Object.entries(ROPA)) for (const n of lista) grupoDe[n] = g;
      if (cfg.mangaCorta) { grupoDe.lowerarm_l = grupoDe.lowerarm_r = undefined; }
      const ropa = new Float32Array(si.count * 3);
      for (let i = 0; i < si.count; i++) for (let k = 0; k < 4; k++) {
        const g = grupoDe[nombres[si.getComponent(i, k)]], w = sw.getComponent(i, k);
        if (g === 'camisa') ropa[i * 3] += w; else if (g === 'pantalon') ropa[i * 3 + 1] += w; else if (g === 'zapatos') ropa[i * 3 + 2] += w;
      }
      // bordes más nítidos, como una prenda real
      for (let i = 0; i < ropa.length; i++) ropa[i] = THREE.MathUtils.smoothstep(ropa[i], 0.35, 0.65);
      o.geometry = o.geometry.clone(); o.geometry.setAttribute('ropa', new THREE.BufferAttribute(ropa, 3));
      const u = {uCamisa: {value: new THREE.Color(cfg.camisa)}, uPantalon: {value: new THREE.Color(cfg.pantalon)}, uZapatos: {value: new THREE.Color(cfg.zapatos)}};
      mat.onBeforeCompile = sh => {
        Object.assign(sh.uniforms, u);
        sh.vertexShader = 'attribute vec3 ropa;\nvarying vec3 vRopa;\n' + sh.vertexShader.replace('#include <begin_vertex>', '#include <begin_vertex>\nvRopa = ropa;');
        sh.fragmentShader = 'uniform vec3 uCamisa, uPantalon, uZapatos;\nvarying vec3 vRopa;\n' + sh.fragmentShader
          .replace('#include <map_fragment>', `#include <map_fragment>
            float tela = clamp(vRopa.x + vRopa.y + vRopa.z, 0.0, 1.0);
            vec3 colTela = (uCamisa * vRopa.x + uPantalon * vRopa.y + uZapatos * vRopa.z) / max(tela, 0.001);
            diffuseColor.rgb = mix(diffuseColor.rgb, colTela * (0.94 + 0.06 * sin(vRopa.x * 40.0)), tela);`)
          .replace('#include <normal_fragment_maps>', `#include <normal_fragment_maps>
            normal = normalize(mix(normal, nonPerturbedNormal, clamp(vRopa.x + vRopa.y + vRopa.z, 0.0, 1.0) * 0.9));`)
          .replace('#include <roughnessmap_fragment>', `#include <roughnessmap_fragment>
            roughnessFactor = mix(roughnessFactor, mix(0.85, 0.45, vRopa.z), clamp(vRopa.x + vRopa.y + vRopa.z, 0.0, 1.0));`);
      };
      mat.customProgramCacheKey = () => 'ropa';
    });
    // tono para las cejas y ojos: se quedan como vienen
    posar(raiz, H, p.sentado);
    raiz.updateMatrixWorld(true);
    if (p.sentado && H.pelvis) {     // sentar la cadera sobre la silla
      const y = H.pelvis.getWorldPosition(_v1).y; raiz.position.y += 0.56 - y;
      raiz.position.z -= 0.06;
    }
    // reemplaza la figura simple
    p.cuerpo.children.forEach(c => c.visible = false);
    p.cuerpo.add(raiz);
    if (cabeza) {
      raiz.updateMatrixWorld(true);
      const arriba = new THREE.Vector3(0, 1, 0).applyQuaternion(cabeza.getWorldQuaternion(new THREE.Quaternion()).invert().multiply(p.g.getWorldQuaternion(new THREE.Quaternion())));
      p.huesoCabeza = {hueso: cabeza, base: cabeza.quaternion.clone(), eje: arriba.normalize(), ang: 0};
    }
  }
}

// ---------- API para el script principal ----------
window.OFICINA = {
  entrar() { ajustar(); pintarPizarra(); setTimeout(ajustar, 50); alEntrar(); },
  salir() { soltarRaton(); },
  alRecibirTicket,
  refrescar() { pintarPizarra(); },
  irDirecto,
  _ver(x, z, g, c) { yo.x = x; yo.z = z; yo.giro = g; yo.cabeceo = c; }   // para pruebas
};
yo.giro = 0;
pintarPizarra(); pintarReloj(); ajustar();
servidorCaido(INC().servidor === 1); internetCaido(INC().internet === 1);
requestAnimationFrame(bucle);
setTimeout(cargarModelos, 300);
if (J.enOficina()) window.OFICINA.entrar();
document.body.classList.add('oficina-lista');
