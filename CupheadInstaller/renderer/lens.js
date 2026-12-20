'use strict';

// Bend only the outer few pixels of the actual backdrop. The map encodes
// sample offsets in R and G, so the text and the flat center stay sharp.
(() => {
  const svg = name => document.createElementNS('http://www.w3.org/2000/svg', name);
  const defs = svg('defs');
  document.querySelector('.icons').append(defs);
  const motion = matchMedia('(prefers-reduced-motion: no-preference)');
  const canvas = document.createElement('canvas');
  const context = canvas.getContext('2d');
  function map(width, height) {
    canvas.width = width;
    canvas.height = height;
    const pixels = context.createImageData(width, height);
    const radius = height / 2;
    const bevel = Math.min(8, radius * .31);
    for (let y = 0; y < height; y++) {
      for (let x = 0; x < width; x++) {
        const dx = x + .5 - Math.max(radius, Math.min(width - radius, x + .5));
        const dy = y + .5 - radius;
        const r = Math.hypot(dx, dy);
        const t = Math.max(0, Math.min(1, (radius - r) / bevel));
        const bend = r ? -122 * (1 - t) ** 2 / r : 0;
        const p = (y * width + x) * 4;
        pixels.data[p] = 128 + bend * dx;
        pixels.data[p + 1] = 128 + bend * dy;
        pixels.data[p + 3] = 255;
      }
    }
    context.putImageData(pixels, 0, 0);
    return canvas.toDataURL();
  }

  const observer = new ResizeObserver(entries => {
    const maps = new Map();
    for (const entry of entries) {
      const lens = entry.target;
      const width = Math.round(entry.contentRect.width);
      const height = Math.round(entry.contentRect.height);
      if (!width || !height) continue;
      const key = width + 'x' + height;
      if (key === lens.dataset.size) continue;
      lens.dataset.size = key;
      if (!maps.has(key)) maps.set(key, map(width, height));
      document.getElementById('edge-' + lens.parentNode.id).firstChild.setAttribute('href', maps.get(key));
    }
  });

  for (const button of document.querySelectorAll('.key')) {
    const lens = document.createElement('span');
    lens.className = 'lens';
    lens.setAttribute('aria-hidden','true');
    const filter = svg('filter');
    filter.id = 'edge-' + button.id;
    filter.setAttribute('color-interpolation-filters', 'sRGB');
    for (const [name, value] of Object.entries({x:'0%', y:'0%', width:'100%', height:'100%'}))
      filter.setAttribute(name, value);
    const image = svg('feImage');
    image.setAttribute('preserveAspectRatio', 'none');
    image.setAttribute('result', 'map');
    const displace = svg('feDisplacementMap');
    for (const [name, value] of Object.entries({in:'SourceGraphic', in2:'map', scale:'24', xChannelSelector:'R', yChannelSelector:'G'}))
      displace.setAttribute(name, value);
    filter.append(image, displace);
    defs.append(filter);
    lens.style.backdropFilter = 'url(#' + filter.id + ')';
    button.prepend(lens);
    observer.observe(lens);
    button.addEventListener('pointermove', event => {
      if (!motion.matches || button.disabled) return;
      const bounds = button.getBoundingClientRect();
      lens.style.setProperty('--shine', ((event.clientX - bounds.left) / bounds.width * 100).toFixed(1) + '%');
    });
    button.addEventListener('pointerleave', () => lens.style.removeProperty('--shine'));
  }
})();
