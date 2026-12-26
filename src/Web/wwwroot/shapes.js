// Vendora's shapes, available in CSS as clip-path values: var(--polygon-cookie), var(--polygon-sunny), and so on.
// Every shape has the same number of points, so the browser can morph one into another in a transition.
(() => {
  const POINTS = 144;
  const TAU = Math.PI * 2;
  const { abs, cos, sin, min, sqrt, PI } = Math;

  // Each function returns the distance from the centre (0 to 1) at a given angle.
  const shapes = {
    circle: () => 1,
    cookie: t => .93 + .07 * cos(9 * t),
    sunny: t => .91 + .09 * cos(8 * t),
    burst: t => .9 + .1 * cos(12 * t),
    flower: t => .88 + .12 * cos(6 * t),
    puff: t => .84 + .16 * cos(4 * t),
    clover: t => .74 + .26 * abs(cos(2 * t)) ** .7,
    square: t => .86 * (abs(cos(t)) ** 4.2 + abs(sin(t)) ** 4.2) ** (-1 / 4.2),
    gem: t => .98 * cos(PI / 6) / cos((t + PI / 6) % (PI / 3) - PI / 6),
    oval: t => .62 / sqrt((.62 * cos(t + .7)) ** 2 + sin(t + .7) ** 2)
  };

  const polygon = radius => {
    const points = Array.from({ length: POINTS }, (_, i) => {
      const angle = i / POINTS * TAU;
      const r = min(radius(angle), 1) * 50;
      return `${(50 + r * cos(angle)).toFixed(1)}% ${(50 + r * sin(angle)).toFixed(1)}%`;
    });
    return `polygon(${points.join(',')})`;
  };

  const sheet = new CSSStyleSheet();
  sheet.replaceSync(`:root{${Object.entries(shapes).map(([name, radius]) => `--polygon-${name}:${polygon(radius)}`).join(';')}}`);
  document.adoptedStyleSheets = [...document.adoptedStyleSheets, sheet];
})();
