"""Draws the animated README pictures docs/banner.svg and docs/lights.svg. Run from the repo root."""
import math, random
random.seed(8)
W, H = 1200, 420

def hill(y, a, f, ph):
    pts = [f"{x},{y + a*math.sin(x/W*f + ph) + a*.4*math.sin(x/W*f*2.3 + ph):.0f}" for x in range(0, W + 1, 24)]
    return f"M0,{H} L" + " L".join(pts) + f" L{W},{H}Z"

flakes = []
for i in range(95):
    d = random.random()**2.2
    r, o, dur, x, sway = 1 + d*8, .25 + .65*d**.5, 15 - 10*d, random.uniform(-60, W), random.uniform(12, 50)
    blur = ' filter="url(#b)"' if d > .45 else ''
    flakes.append((d, f'<g class="f" style="animation-duration:{dur:.1f}s;animation-delay:-{random.uniform(0, dur):.1f}s"><circle class="s" style="animation-duration:{random.uniform(2.5, 5):.1f}s;--w:{sway:.0f}px" cx="{x:.0f}" cy="0" r="{r:.1f}" opacity="{o:.2f}"{blur}/></g>'))
flakes = [f for _, f in sorted(flakes)]
far, near = "".join(flakes[:60]), "".join(flakes[60:])

def lights(y, spans, width, sag):
    colors, out, w, n = ["#ff4b40", "#3ddc68", "#4a9bff", "#ffd042", "#ff8a2a"], [], width/spans, 0
    for s in range(spans):
        out.append(f'<path d="M{s*w:.0f},{y} Q{(s+.5)*w:.0f},{y+sag*2} {(s+1)*w:.0f},{y}" fill="none" stroke="#2b6b47" stroke-width="2.5"/>')
        for j in range(4):
            t = (j + .5)/4
            x, yy, c = (s + t)*w, y + sag*4*t*(1 - t), colors[n % 5]
            out.append(f'<g transform="translate({x:.0f},{yy:.0f})"><g class="l" style="animation-delay:-{(n*1.7) % 4:.1f}s"><circle cy="11" r="17" fill="{c}" opacity=".28"/><path d="M-4,4 C-9,11 -5,20 0,24 C5,20 9,11 4,4Z" fill="{c}"/><circle cx="-1.5" cy="11" r="2" fill="#fff" opacity=".8"/></g><rect x="-4" y="-2" width="8" height="8" rx="2" fill="#1f4a32"/></g>')
            n += 1
    return "".join(out)

trees = ""
for i in range(26):
    x, h, y = random.uniform(0, W), random.uniform(34, 74), random.uniform(352, 392)
    trees += "".join(f'<path d="M{x:.0f},{y-h+k*h*.22:.0f} l{h*(.14+.07*k):.0f},{h*.42:.0f} h-{2*h*(.14+.07*k):.0f}z"/>' for k in range(3))

css = '''@keyframes fall{from{transform:translateY(-20px)}to{transform:translateY(460px)}}@keyframes sway{from{transform:translateX(0)}to{transform:translateX(var(--w))}}@keyframes glow{0%,100%{opacity:1}50%{opacity:.35}}@keyframes in{from{opacity:0;transform:translateY(14px)}to{opacity:1;transform:none}}
.f{animation:fall linear infinite}.s{animation:sway ease-in-out infinite alternate}.l{animation:glow 4s ease-in-out infinite}.t{animation:in 1.4s ease-out both}.t2{animation-delay:.5s}@media(prefers-reduced-motion:reduce){*{animation:none!important}}'''
font = '''font-family="'Segoe UI',Inter,system-ui,-apple-system,sans-serif" text-anchor="middle"'''
open("docs/banner.svg", "w").write(f'''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {W} {H}" role="img" aria-label="Snowdrift: snow, lights and visitors for your screen"><style>{css}</style><defs><linearGradient id="n" x2="0" y2="1"><stop stop-color="#0b1535"/><stop offset=".6" stop-color="#234a86"/><stop offset="1" stop-color="#7ea6d6"/></linearGradient><filter id="b" x="-50%" y="-50%" width="200%" height="200%"><feGaussianBlur stdDeviation="1.6"/></filter><clipPath id="c"><rect width="{W}" height="{H}" rx="22"/></clipPath></defs><g clip-path="url(#c)"><rect width="{W}" height="{H}" fill="url(#n)"/><path d="{hill(318, 18, 6, 1)}" fill="#3a5f9c"/><path d="{hill(352, 14, 5, 3)}" fill="#223f73"/><g fill="#182f5a">{trees}</g><path d="{hill(394, 8, 7, 2)}" fill="#e6effa"/><g fill="#fff">{far}</g><text class="t" x="600" y="212" {font} font-size="104" font-weight="700" fill="#fff" letter-spacing="-2">Snowdrift</text><text class="t t2" x="600" y="262" {font} font-size="27" fill="#d7e6fb">Real snow, Christmas lights and little visitors for your screen</text><g fill="#fff">{near}</g>{lights(4, 10, W, 14)}</g></svg>''')
open("docs/lights.svg", "w").write(f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1200 52" role="img" aria-label="String of lights"><style>{css}</style>{lights(3, 12, 1200, 11)}</svg>')
