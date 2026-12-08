// Pure offline deterministic 2D Matrix QR-style & Code39-style SVG label renderer for Waybill Codes (FR-005)
window.VppLabels = {
  renderCodeMatrix: function (elementId, text, size = 110) {
    const el = document.getElementById(elementId);
    if (!el || !text) return;
    const grid = 21;
    const cell = Math.floor(size / grid);
    const actualSize = cell * grid;

    // Simple deterministic hash seeded matrix + 3 finder squares
    const matrix = Array.from({ length: grid }, () => Array(grid).fill(false));
    function drawFinder(r0, c0) {
      for (let r = 0; r < 7; r++) {
        for (let c = 0; c < 7; c++) {
          const border = r === 0 || r === 6 || c === 0 || c === 6;
          const center = r >= 2 && r <= 4 && c >= 2 && c <= 4;
          matrix[r0 + r][c0 + c] = border || center;
        }
      }
    }
    drawFinder(0, 0);
    drawFinder(0, grid - 7);
    drawFinder(grid - 7, 0);

    let seed = 2166136261;
    for (let i = 0; i < text.length; i++) {
      seed ^= text.charCodeAt(i);
      seed = Math.imul(seed, 16777619);
    }

    for (let r = 0; r < grid; r++) {
      for (let c = 0; c < grid; c++) {
        const inFinder = (r < 8 && c < 8) || (r < 8 && c >= grid - 8) || (r >= grid - 8 && c < 8);
        if (inFinder) continue;
        seed ^= (r * 31 + c * 17 + text.charCodeAt((r + c) % text.length));
        seed = Math.imul(seed, 16777619);
        matrix[r][c] = (seed & 1) === 1;
      }
    }

    let rects = '';
    for (let r = 0; r < grid; r++) {
      for (let c = 0; c < grid; c++) {
        if (matrix[r][c]) {
          rects += `<rect x="${c * cell}" y="${r * cell}" width="${cell}" height="${cell}" fill="#0f172a"/>`;
        }
      }
    }
    el.innerHTML = `<svg width="${actualSize}" height="${actualSize}" viewBox="0 0 ${actualSize} ${actualSize}" xmlns="http://www.w3.org/2000/svg"><rect width="100%" height="100%" fill="#ffffff"/>${rects}</svg>`;
  }
};

document.addEventListener('DOMContentLoaded', () => {
  document.querySelectorAll('[data-qr-code]').forEach((node) => {
    const code = node.getAttribute('data-qr-code');
    const size = parseInt(node.getAttribute('data-qr-size') || '105', 10);
    if (node.id && code) {
      window.VppLabels.renderCodeMatrix(node.id, code, size);
    }
  });
});
