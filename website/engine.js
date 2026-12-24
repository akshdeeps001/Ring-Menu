// A small WebGL 2 renderer, shared by the launch film and this site: lit bevelled shapes, text and icons in 3D, and a camera with real motion blur.
// In the film each frame is the average of several moments and lens positions, then gets glow, lens fringing and grain (frame).
// On the site one moment is drawn with smooth edges on a see-through background (live).
(function () {
  const TAU = Math.PI * 2;
  // ---- Matrices (column-major) ----
  const I = () => [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1];
  const mul2 = (a, b) => { const o = new Array(16); for (let c = 0; c < 4; c++) for (let r = 0; r < 4; r++) o[c * 4 + r] = a[r] * b[c * 4] + a[r + 4] * b[c * 4 + 1] + a[r + 8] * b[c * 4 + 2] + a[r + 12] * b[c * 4 + 3]; return o; };
  const mul = (...m) => m.reduce(mul2);
  const T = (x, y, z = 0) => [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, x, y, z, 1], S = (x, y = x, z = x) => [x, 0, 0, 0, 0, y, 0, 0, 0, 0, z, 0, 0, 0, 0, 1];
  const RX = (a) => { const c = Math.cos(a), s = Math.sin(a); return [1, 0, 0, 0, 0, c, s, 0, 0, -s, c, 0, 0, 0, 0, 1]; }, RY = (a) => { const c = Math.cos(a), s = Math.sin(a); return [c, 0, -s, 0, 0, 1, 0, 0, s, 0, c, 0, 0, 0, 0, 1]; }, RZ = (a) => { const c = Math.cos(a), s = Math.sin(a); return [c, s, 0, 0, -s, c, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1]; };
  const persp = (fov, asp, n, f) => { const k = 1 / Math.tan(fov / 2); return [k / asp, 0, 0, 0, 0, k, 0, 0, 0, 0, (f + n) / (n - f), -1, 0, 0, 2 * f * n / (n - f), 0]; };
  const sub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]], dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2], cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]], norm = (a) => { const l = Math.hypot(...a) || 1; return a.map((x) => x / l); };
  const point = (m, p) => [0, 1, 2].map((r) => m[r] * p[0] + m[r + 4] * p[1] + m[r + 8] * p[2] + m[r + 12]);
  const lin = (h) => [1, 3, 5].map((k) => Math.pow(parseInt(h.slice(k, k + 2), 16) / 255, 2.2)), scale = (c, k) => c.map((x) => x * k), blend = (a, b, t) => a.map((x, i) => x + (b[i] - x) * t);

  // ---- Shapes ----
  // An outline of { x, y, nx, ny, ox, oy } becomes a solid with rounded edges; cap lists the triangles of its face.
  function extrude(pts, cap, h, bev) {
    const n = pts.length, v = [], ix = [], rows = [];
    const row = (inset, z, k, nz) => { rows.push(v.length / 6); for (const p of pts) v.push(p.x - (p.ox === undefined ? p.nx : p.ox) * inset, p.y - (p.oy === undefined ? p.ny : p.oy) * inset, z, p.nx * k, p.ny * k, nz); };
    row(bev, h / 2, 0, 1); for (let i = 0; i <= 4; i++) { const a = i / 4 * Math.PI / 2; row(bev * (1 - Math.sin(a)), h / 2 - bev + bev * Math.cos(a), Math.sin(a), Math.cos(a)); }
    for (let i = 0; i <= 2; i++) { const a = i / 2 * Math.PI / 2; row(bev * (1 - Math.cos(a)), -h / 2 + bev - bev * Math.sin(a), Math.cos(a), -Math.sin(a)); } row(bev, -h / 2, 0, -1);
    for (let r = 1; r < rows.length - 2; r++) for (let i = 0; i < n; i++) { const a = rows[r] + i, b = rows[r] + (i + 1) % n, c = rows[r + 1] + i, d = rows[r + 1] + (i + 1) % n; ix.push(a, c, b, b, c, d); }
    for (const t of cap) { ix.push(rows[0] + t); } for (const t of cap) ix.push(rows[rows.length - 1] + t);
    return { v: new Float32Array(v), ix: new Uint32Array(ix) };
  }
  const fan = (n) => { const o = []; for (let i = 1; i < n - 1; i++) o.push(0, i, i + 1); return o; };
  // One slice, pointing along +x.
  function slicePts(n, ro, ri, corner = 0.06, gap = 0.05) {
    const sw = TAU / n, a = ro - corner, b = ri + corner, e = gap / 2 + corner, ao = sw / 2 - Math.asin(e / a), ai = Math.max(0.001, sw / 2 - Math.asin(Math.min(1, e / b))), K = 8, M = 30, P = [], side = sw / 2 + Math.PI / 2;
    const at = (cx, cy, g) => P.push({ x: cx + corner * Math.cos(g), y: cy + corner * Math.sin(g), nx: Math.cos(g), ny: Math.sin(g) }), lp = (x, y, t) => x + (y - x) * t;
    for (let i = 0; i < K; i++) at(a * Math.cos(-ao), a * Math.sin(-ao), lp(-side, -ao, i / K));
    for (let i = 0; i <= M; i++) { const g = lp(-ao, ao, i / M); at(a * Math.cos(g), a * Math.sin(g), g); }
    for (let i = 1; i <= K; i++) at(a * Math.cos(ao), a * Math.sin(ao), lp(ao, side, i / K));
    for (let i = 0; i < K; i++) at(b * Math.cos(ai), b * Math.sin(ai), lp(side, ai + Math.PI, i / K));
    for (let i = 0; i <= M; i++) { const g = lp(ai, -ai, i / M); at(b * Math.cos(g), b * Math.sin(g), g + Math.PI); }
    for (let i = 1; i <= K; i++) at(b * Math.cos(ai), -b * Math.sin(ai), lp(Math.PI - ai, TAU - side, i / K));
    const H = P.length / 2, cap = []; for (let i = 0; i < H - 1; i++) { const q = 2 * H - 1 - i; cap.push(i, i + 1, q, i + 1, q - 1, q); }
    return [P, cap];
  }
  const circle = (r, n = 96) => Array.from({ length: n }, (_, i) => { const a = i / n * TAU; return { x: r * Math.cos(a), y: r * Math.sin(a), nx: Math.cos(a), ny: Math.sin(a) }; });
  const roundRect = (w, h, r, k = 8) => [[1, 1], [-1, 1], [-1, -1], [1, -1]].flatMap(([sx, sy], q) => Array.from({ length: k + 1 }, (_, i) => { const a = (q + i / k) * Math.PI / 2; return { x: sx * (w / 2 - r) + r * Math.cos(a), y: sy * (h / 2 - r) + r * Math.sin(a), nx: Math.cos(a), ny: Math.sin(a) }; }));
  // A polygon with sharp corners: each edge keeps its own shading, corners move along their mitre.
  function sharp(p, tris) {
    const n = p.length, area = p.reduce((s, a, i) => { const b = p[(i + 1) % n]; return s + a[0] * b[1] - b[0] * a[1]; }, 0), sg = area > 0 ? 1 : -1, nor = p.map((a, i) => { const b = p[(i + 1) % n], l = Math.hypot(b[0] - a[0], b[1] - a[1]); return [sg * (b[1] - a[1]) / l, -sg * (b[0] - a[0]) / l]; });
    const mit = p.map((_, i) => { const a = nor[(i + n - 1) % n], b = nor[i], d = 1 + a[0] * b[0] + a[1] * b[1]; return [(a[0] + b[0]) / d, (a[1] + b[1]) / d]; }), pts = [];
    p.forEach((a, i) => { const j = (i + 1) % n; pts.push({ x: a[0], y: a[1], nx: nor[i][0], ny: nor[i][1], ox: mit[i][0], oy: mit[i][1] }, { x: p[j][0], y: p[j][1], nx: nor[i][0], ny: nor[i][1], ox: mit[j][0], oy: mit[j][1] }); });
    return [pts, tris.map((t) => t * 2)];
  }
  // A computer mouse: a smooth dome on a rounded oval.
  function domeMesh() {
    const U = 96, V = 40, v = [], ix = [], P = (u, w) => { const a = u * TAU, c = Math.cos(a), s = Math.sin(a), q = 2 / 2.7, r = w; return [0.31 * r * Math.sign(c) * Math.abs(c) ** q, 0.5 * r * Math.sign(s) * Math.abs(s) ** q, 0.27 * Math.pow(Math.max(0, 1 - Math.pow(r, 3.2)), 0.5) * (1 - 0.16 * s * r)]; };
    for (let j = 0; j <= V; j++) for (let i = 0; i <= U; i++) { const w = Math.sin(j / V * Math.PI / 2), u = i / U, p = P(u, w), e = 1e-3, w1 = Math.min(0.9999, w + e), w0 = Math.max(0.0005, w - e), du = sub(P(u + e, Math.max(0.002, w)), P(u - e, Math.max(0.002, w))), dv = sub(P(u, w1), P(u, w0)); let n = norm(cross(dv, du)); if (n[2] < 0) n = n.map((x) => -x); if (j === 0) n = [0, 0, 1]; v.push(...p, ...n); }
    for (let j = 0; j < V; j++) for (let i = 0; i < U; i++) { const a = j * (U + 1) + i, b = a + U + 1; ix.push(a, b, a + 1, a + 1, b, b + 1); }
    return { v: new Float32Array(v), ix: new Uint32Array(ix) };
  }

  // ---- Shaders ----
  const HEAD = '#version 300 es\nprecision highp float;\n';
  const VS = HEAD + `layout(location=0) in vec3 p; layout(location=1) in vec3 n; uniform mat4 V,M; uniform vec4 mir; out vec3 wp,wn,lp; void main(){ vec4 w=M*vec4(p,1.); wn=mat3(M)*n; if(mir.x>.5){ w.y=2.*mir.y-w.y; wn.y=-wn.y; } wp=w.xyz; lp=p; gl_Position=V*w; }`;
  const FS = HEAD + `in vec3 wp,wn,lp; out vec4 o; uniform vec3 eye,col,emit; uniform float rough,metal,amb,kind,alpha; uniform vec4 mir; uniform vec3 pl[3],pc[3];
  float box(vec3 d,vec3 z,vec2 s,float e){ z=normalize(z); vec3 x=normalize(cross(vec3(0.,1.,.01),z)),y=cross(z,x); float k=dot(d,z); if(k<=.02) return 0.; vec2 q=abs(vec2(dot(d,x),dot(d,y))/k); return smoothstep(s.x+e,s.x-e,q.x)*smoothstep(s.y+e,s.y-e,q.y); }
  vec3 env(vec3 d,float r){ float e=mix(.03,.55,r); vec3 c=mix(vec3(.010,.012,.016),vec3(.05,.057,.07),smoothstep(-1.,1.,d.y));
    c+=box(d,vec3(-.55,.75,.55),vec2(.75,.32),e)*vec3(3.4,3.5,3.7); c+=box(d,vec3(1.,.12,.42),vec2(.10,.95),e)*vec3(2.6,2.9,3.4); c+=box(d,vec3(-.95,-.1,.2),vec2(.07,.8),e)*vec3(2.4,1.7,.8); c+=box(d,vec3(.15,-.9,.35),vec2(.9,.12),e)*vec3(1.2,.75,.25); c+=box(d,vec3(.3,.55,1.),vec2(.5,.10),e)*vec3(.55); return c; }
  void main(){ vec3 N=normalize(wn),E=normalize(eye-wp); if(dot(N,E)<0.) N=-N; vec3 c=col; float ro=rough;
    if(kind>.5&&kind<1.5){ float g=0.; if(lp.y>.06) g=max(g,smoothstep(.0065,.003,abs(lp.x))); g=max(g,smoothstep(.0065,.003,abs(lp.y-.06-.06*lp.x*lp.x))); if(length(vec2(lp.x*1.9,(lp.y-.27)*.8))<.085) g=1.; c*=1.-.93*g; ro=mix(ro,.8,g); }
    vec3 L=normalize(vec3(-.45,.8,.65)); float dl=max(dot(N,L),0.); vec3 dif=c*(1.-metal)*(amb+.75*dl+.10*max(dot(N,vec3(.8,.1,.5)),0.)); vec3 F0=mix(vec3(.045),c,metal); float f=pow(1.-max(dot(N,E),0.),5.); vec3 F=F0+(1.-F0)*f*(1.-ro*.7);
    vec3 s=env(reflect(-E,N),ro)*F; for(int i=0;i<3;i++){ vec3 q=pl[i]-wp; float d=dot(q,q); q/=sqrt(d+1e-4); float at=1./(1.+d*1.6); dif+=c*pc[i]*max(dot(N,q),0.)*at; vec3 h=normalize(q+E); s+=pc[i]*pow(max(dot(N,h),0.),mix(90.,8.,ro))*at*F*3.; }
    vec3 r=dif+s+emit; float a=alpha; if(mir.x>.5){ if(wp.y>mir.y) discard; a*=mir.z*exp(-(mir.y-wp.y)*mir.w); } o=vec4(r*a,a); }`;
  const VQ = HEAD + `layout(location=0) in vec2 p; uniform mat4 V,M; uniform vec4 uv,mir; out vec2 q,t; out float wy; void main(){ q=p*2.-1.; t=mix(uv.xy,uv.zw,p); vec4 w=M*vec4(q,0.,1.); if(mir.x>.5) w.y=2.*mir.y-w.y; wy=w.y; gl_Position=V*w; }`;
  const FQ = HEAD + `in vec2 q,t; in float wy; out vec4 o; uniform sampler2D tx; uniform vec4 col,mir; uniform float mode,k; void main(){ float a; float r=length(q);
    if(mode<.5) a=texture(tx,vec2(t.x,t.y)).a; else if(mode<1.5) a=exp(-r*r*5.)*smoothstep(1.,.7,r); else if(mode<2.5){ float d=abs(r-(1.-k*2.)); a=exp(-d*d/(k*k)*2.)*smoothstep(1.,.98,r); } else if(mode<3.5) a=exp(-q.y*q.y*6.)*smoothstep(1.,.0,abs(q.x)); else if(mode<4.5) a=smoothstep(1.,1.-k,max(abs(q.x),abs(q.y))); else a=exp(-r*r*3.2)*smoothstep(1.,.6,r);
    vec4 c=vec4(col.rgb*col.a*a,(mode>.5&&mode<3.5)?0.:col.a*a); if(mir.x>.5){ if(wy>mir.y) discard; float g=mir.z*exp(-(mir.y-wy)*mir.w); c*=g; } o=c; }`;
  const VF = HEAD + `layout(location=0) in vec2 p; out vec2 u; void main(){ u=p; gl_Position=vec4(p*2.-1.,0.,1.); }`;
  const NOISE = `float hs(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); } float ns(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(hs(i),hs(i+vec2(1,0)),f.x),mix(hs(i+vec2(0,1)),hs(i+vec2(1,1)),f.x),f.y); }`;
  const BG = HEAD + `in vec2 u; out vec4 o; uniform vec3 a,b; uniform vec4 c; uniform float tm; ${NOISE} void main(){ vec2 q=(u-c.xy)*vec2(16./9.,1.); float d=length(q)/c.z; float n=ns(q*2.2+tm*.10)*.6+ns(q*5.-tm*.14)*.4; float g=exp(-d*d*1.6)*(1.+c.w*(n-.5)); o=vec4(mix(b,a,clamp(g,0.,1.)),1.); }`;
  const ADD = HEAD + `in vec2 u; out vec4 o; uniform sampler2D tx; uniform float k; void main(){ o=min(texture(tx,u),vec4(40.))*k; }`;
  const DOWN = HEAD + `in vec2 u; out vec4 o; uniform sampler2D tx; uniform vec2 px; uniform float th; void main(){ vec3 c=texture(tx,u).rgb*4.; for(int i=0;i<4;i++){ vec2 d=vec2(i<2?-1.:1.,i%2==0?-1.:1.); c+=texture(tx,u+d*px).rgb*2.; } for(int i=0;i<4;i++){ vec2 d=i==0?vec2(2,0):i==1?vec2(-2,0):i==2?vec2(0,2):vec2(0,-2); c+=texture(tx,u+d*px).rgb; } c/=16.; if(th>0.){ float l=max(c.r,max(c.g,c.b)); c*=smoothstep(th,th*2.6,l); } o=vec4(c,1.); }`;
  const UP = HEAD + `in vec2 u; out vec4 o; uniform sampler2D tx; uniform vec2 px; uniform float k; void main(){ vec3 c=vec3(0.); for(int x=-1;x<=1;x++) for(int y=-1;y<=1;y++) c+=texture(tx,u+vec2(x,y)*px).rgb*float((2-abs(x))*(2-abs(y))); o=vec4(c/16.*k,1.); }`;
  const POST = HEAD + `in vec2 u; out vec4 o; uniform sampler2D tx,bl; uniform float bloom,ca,vig,grain,seed,glitch,expo,sat,fade; uniform vec4 shock[2]; ${NOISE}
  vec3 tone(vec3 x){ float m=max(x.r,max(x.g,x.b)); vec3 y=x/max(m,1e-5); float t=m<.62?m:.62+.38*(1.-exp(-(m-.62)/.38)); vec3 c=y*t; float w=clamp((m-2.6)*.09,0.,.6); return mix(c,vec3(t),w); }
  void main(){ vec2 p=u; for(int i=0;i<2;i++){ vec2 q=(p-shock[i].xy)*vec2(16./9.,1.); float d=length(q)+1e-4,x=(d-shock[i].z)/.07; p-=q/d*vec2(9./16.,1.)*exp(-x*x)*shock[i].w; }
    if(glitch>0.){ float y=floor(p.y*22.+seed*7.); float r=hs(vec2(y,floor(seed*9.))); p.x+=(r>.62?(r-.8)*.5:0.)*glitch; }
    vec2 c=p-.5; float r2=dot(c,c); vec2 d=c*(ca*(.25+r2*3.)+glitch*.02); vec3 a=vec3(texture(tx,p+d).r,texture(tx,p).g,texture(tx,p-d).b); vec3 b=vec3(texture(bl,p+d*1.5).r,texture(bl,p).g,texture(bl,p-d*1.5).b);
    vec3 x=(a+b*bloom)*expo; x*=1.-vig*smoothstep(.12,.62,r2*(1.+.2*abs(c.x))); x=tone(x); float l=dot(x,vec3(.2126,.7152,.0722)); x=max(mix(vec3(l),x,sat),0.); x*=fade; x=pow(x,vec3(1./2.2)); float g=hs(gl_FragCoord.xy*.731+seed*37.)-.5; x+=g*(grain*(1.-l*.6)+1./255.); o=vec4(x,1.); }`;

  const LIVE = HEAD + `in vec2 u; out vec4 o; uniform sampler2D tx,bl; uniform float bloom; uniform vec4 box; ${NOISE}
  vec3 tone(vec3 x){ float m=max(x.r,max(x.g,x.b)); vec3 y=x/max(m,1e-5); float t=m<.62?m:.62+.38*(1.-exp(-(m-.62)/.38)); float w=clamp((m-2.6)*.09,0.,.6); return mix(y*t,vec3(t),w); }
  float lum(vec4 s){ return sqrt(min(max(s.r,max(s.g,s.b)),1.))+s.a; }
  // Edges are smoothed here: where brightness or cover jumps, blend along the edge. Drawing several samples per pixel looks the same and costs most of a small graphics chip.
  vec4 look(vec2 p){ vec4 s=texture(tx,p); float a=min(s.a,1.); return vec4(pow(tone(s.rgb),vec3(1./2.2))*(a>.004?pow(a,.5455):1.),a); }
  vec4 edge(vec2 p){ vec2 q=1./vec2(textureSize(tx,0)); float m=lum(texture(tx,p)),nw=lum(texture(tx,p+vec2(-.5,.5)*q)),ne=lum(texture(tx,p+vec2(.5,.5)*q)),sw=lum(texture(tx,p+vec2(-.5,-.5)*q)),se=lum(texture(tx,p+vec2(.5,-.5)*q));
    float lo=min(m,min(min(nw,ne),min(sw,se))),hi=max(m,max(max(nw,ne),max(sw,se))); if(hi-lo<max(.03,hi*.08)) return look(p);
    vec2 d=vec2(sw+se-nw-ne,nw+sw-ne-se); float k=1./(min(abs(d.x),abs(d.y))+max((nw+ne+sw+se)*.03125,.0078)); d=clamp(d*k,-6.,6.)*q;
    vec4 A=.5*(look(p-d*.1667)+look(p+d*.1667)),B=A*.5+.25*(look(p-d*.5)+look(p+d*.5)); float l=B.a+max(B.r,max(B.g,B.b)); return l<lo||l>hi?A:B; }
  void main(){ vec4 s=edge(u); float a=s.a; vec3 c=s.rgb; vec2 e=smoothstep(vec2(0.),vec2(.16),(u-box.xy)/(box.zw-box.xy))*smoothstep(vec2(0.),vec2(.16),(box.zw-u)/(box.zw-box.xy)); vec3 b=tone(texture(bl,u).rgb*bloom*e.x*e.y); float l=max(b.r,max(b.g,b.b)); b*=pow(l+1e-5,1./2.2-1.); c+=b*(1.-a*.55); c+=(hs(gl_FragCoord.xy*.731)-.5)/255.*step(.004,a+l); o=vec4(min(c,1.),clamp(max(a,l*.25),0.,1.)); }`;

  window.Engine = function (canvas, FONT, opt = {}) {
    let W = canvas.width, H = canvas.height; const g = canvas.getContext('webgl2', { alpha: !!opt.live, antialias: false, depth: !opt.live, stencil: false, preserveDrawingBuffer: !opt.live, powerPreference: 'high-performance' });
    if (!g || !g.getExtension('EXT_color_buffer_float')) throw new Error('This film needs WebGL 2 with float buffers'); g.getExtension('OES_texture_float_linear');
    const prog = (v, f) => { const p = g.createProgram(); for (const [k, s] of [[g.VERTEX_SHADER, v], [g.FRAGMENT_SHADER, f]]) { const x = g.createShader(k); g.shaderSource(x, s); g.compileShader(x); if (!g.getShaderParameter(x, g.COMPILE_STATUS)) throw new Error(g.getShaderInfoLog(x)); g.attachShader(p, x); } g.linkProgram(p); if (!g.getProgramParameter(p, g.LINK_STATUS)) throw new Error(g.getProgramInfoLog(p)); const u = {}; for (let i = 0; i < g.getProgramParameter(p, g.ACTIVE_UNIFORMS); i++) { const n = g.getActiveUniform(p, i).name; u[n.replace('[0]', '')] = g.getUniformLocation(p, n); } return { p, u }; };
    const P = { mesh: prog(VS, FS), quad: prog(VQ, FQ), down: prog(VF, DOWN), up: prog(VF, UP), ...(opt.live ? { live: prog(VF, LIVE) } : { bg: prog(VF, BG), add: prog(VF, ADD), post: prog(VF, POST) }) };
    const target = (w, h, depth) => { const t = g.createTexture(), f = g.createFramebuffer(); g.bindTexture(g.TEXTURE_2D, t); g.texStorage2D(g.TEXTURE_2D, 1, g.RGBA16F, w, h); for (const [k, v] of [[g.TEXTURE_MIN_FILTER, g.LINEAR], [g.TEXTURE_MAG_FILTER, g.LINEAR], [g.TEXTURE_WRAP_S, g.CLAMP_TO_EDGE], [g.TEXTURE_WRAP_T, g.CLAMP_TO_EDGE]]) g.texParameteri(g.TEXTURE_2D, k, v); g.bindFramebuffer(g.FRAMEBUFFER, f); g.framebufferTexture2D(g.FRAMEBUFFER, g.COLOR_ATTACHMENT0, g.TEXTURE_2D, t, 0); let d; if (depth) { d = g.createRenderbuffer(); g.bindRenderbuffer(g.RENDERBUFFER, d); g.renderbufferStorage(g.RENDERBUFFER, g.DEPTH_COMPONENT24, w, h); g.framebufferRenderbuffer(g.FRAMEBUFFER, g.DEPTH_ATTACHMENT, g.RENDERBUFFER, d); } return { t, f, d, w, h }; };
    let scene, acc, chain = [];
    const drop = (x) => { if (!x) return; if (x.t) g.deleteTexture(x.t); if (x.d) g.deleteRenderbuffer(x.d); g.deleteFramebuffer(x.f); };
    const allocate = () => { [scene, acc, ...chain].forEach(drop); scene = target(W, H, true); acc = opt.live ? null : target(W, H); chain = []; for (let i = opt.live ? 2 : 1; i <= (opt.live ? 6 : 7); i++) chain.push(target(Math.max(1, W >> i), Math.max(1, H >> i))); };
    allocate();
    const quad = g.createVertexArray(); g.bindVertexArray(quad); g.bindBuffer(g.ARRAY_BUFFER, g.createBuffer()); g.bufferData(g.ARRAY_BUFFER, new Float32Array([0, 0, 1, 0, 0, 1, 1, 1]), g.STATIC_DRAW); g.enableVertexAttribArray(0); g.vertexAttribPointer(0, 2, g.FLOAT, false, 0, 0);
    const upload = (m) => { const a = g.createVertexArray(); g.bindVertexArray(a); g.bindBuffer(g.ARRAY_BUFFER, g.createBuffer()); g.bufferData(g.ARRAY_BUFFER, m.v, g.STATIC_DRAW); for (const k of [0, 1]) { g.enableVertexAttribArray(k); g.vertexAttribPointer(k, 3, g.FLOAT, false, 24, k * 12); } g.bindBuffer(g.ELEMENT_ARRAY_BUFFER, g.createBuffer()); g.bufferData(g.ELEMENT_ARRAY_BUFFER, m.ix, g.STATIC_DRAW); return { a, n: m.ix.length }; };
    const made = new Map(), memo = (k, f) => { if (!made.has(k)) made.set(k, f()); return made.get(k); };
    const shape = {
      slice: (n, ro, ri, h = 0.24) => memo(`s${n},${ro.toFixed(3)},${ri.toFixed(3)},${h}`, () => { const [p, c] = slicePts(n, ro, ri); return upload(extrude(p, c, h, 0.035)); }),
      disc: (r, h, b = 0.03) => memo(`d${r.toFixed(3)},${h},${b}`, () => { const p = circle(r); return upload(extrude(p, fan(p.length), h, b)); }),
      tile: (w, h, r, d, b = 0.05) => memo(`t${[w, h, r, d, b]}`, () => { const p = roundRect(w, h, r); return upload(extrude(p, fan(p.length), d, b)); }),
      arrow: () => memo('arrow', () => { const q = [[0, 0], [0, 25.5], [6, 20], [10, 29.5], [14.6, 27.6], [10.7, 18.4], [18.6, 18.4]].map(([x, y]) => [x / 29.5, -y / 29.5]), [p, c] = sharp(q, [0, 1, 2, 0, 2, 5, 0, 5, 6, 2, 3, 4, 2, 4, 5]); return upload(extrude(p, c, 0.14, 0.022)); }),
      mouse: () => memo('mouse', () => upload(domeMesh())),
    };
    // ---- Textures: white shapes, the colour comes later ----
    const texture = (cv) => { const t = g.createTexture(); g.bindTexture(g.TEXTURE_2D, t); g.pixelStorei(g.UNPACK_FLIP_Y_WEBGL, true); g.texImage2D(g.TEXTURE_2D, 0, g.RGBA, g.RGBA, g.UNSIGNED_BYTE, cv); g.pixelStorei(g.UNPACK_FLIP_Y_WEBGL, false); g.generateMipmap(g.TEXTURE_2D); g.texParameteri(g.TEXTURE_2D, g.TEXTURE_MIN_FILTER, g.LINEAR_MIPMAP_LINEAR); g.texParameteri(g.TEXTURE_2D, g.TEXTURE_WRAP_S, g.CLAMP_TO_EDGE); g.texParameteri(g.TEXTURE_2D, g.TEXTURE_WRAP_T, g.CLAMP_TO_EDGE); const e = g.getExtension('EXT_texture_filter_anisotropic'); if (e) g.texParameterf(g.TEXTURE_2D, e.TEXTURE_MAX_ANISOTROPY_EXT, 8); return t; };
    const page = (w, h) => { const c = document.createElement('canvas'); c.width = w; c.height = h; return [c, c.getContext('2d', { willReadFrequently: !!opt.live })]; }; // live: drawn by the processor, so handing it over never makes the graphics chip wait
    const iconTex = (name, weight = 1.8) => memo('i' + name + weight, () => { const Q = opt.live ? 192 : 512, [c, x] = page(Q, Q); x.scale(Q / 512, Q / 512); x.fillStyle = x.strokeStyle = '#fff'; if (name.startsWith('L:')) { const s = name.slice(2); x.font = `700 ${s.length > 2 ? 190 : s.length > 1 ? 250 : 320}px ${FONT}`; x.textAlign = 'center'; x.textBaseline = 'middle'; x.fillText(s, 256, 272); } else { x.translate(64, 64); x.scale(16, 16); x.lineWidth = weight; x.lineCap = x.lineJoin = 'round'; x.stroke(new Path2D(Ring.icons[name])); } return texture(c); });
    const wordTex = (s, w) => memo('w' + w + s, () => {
      const SZ = opt.live ? 120 : 300, pad = SZ / 7.5, [m, y] = page(8, 8); y.font = `${w} ${SZ}px ${FONT}`; const tr = -0.032 * SZ, ch = [...s]; let pen = 0; const L = ch.map((c, i) => { const wd = y.measureText(c).width, k = i ? y.measureText(ch[i - 1] + c).width - y.measureText(ch[i - 1]).width - wd : 0; pen += k; const o = { c, x: pen, w: wd }; pen += wd + tr; return o; });
      let at = pad; L.forEach((l) => { l.t = at; at += l.w + pad * 2; }); const k = Math.min(1, 8192 / at), hgt = Math.round(SZ * 1.5 * k), [c, x] = page(Math.ceil(at * k), hgt); x.scale(k, k); x.fillStyle = '#fff'; x.font = y.font; x.textBaseline = 'alphabetic'; L.forEach((l) => x.fillText(l.c, l.t, SZ * 1.08)); const tw = c.width / k, th = c.height / k;
      return { tex: texture(c), width: (pen - tr) / SZ, L: L.map((l) => ({ c: l.c, x: (l.x + l.w / 2) / SZ, w: (l.w + pad * 1.6) / SZ / 2, uv: [(l.t - pad * 0.8) / tw, 0, (l.t + l.w + pad * 0.8) / tw, 1] })), h: th / SZ / 2, up: (th / 2 - (th - SZ * 1.08)) / SZ };
    });

    // ---- Drawing ----
    const G = { W, H, g, light: [], amb: 0.16 }, hudD = 540 / Math.tan(0.26); let V = I(), VH = I(), eye = [0, 0, 5], mir = [0, 0, 0, 0], cur = null, pass = 0;
    const use = (p) => { if (cur === p) return; cur = p; g.useProgram(p.p); };
    G.mesh = (m, M, o = {}) => {
      if (pass === 1 && o.noMirror) return; use(P.mesh); const u = P.mesh.u, a = o.alpha === undefined ? 1 : o.alpha; if (a <= 0.003) return; g.uniformMatrix4fv(u.V, false, o.hud ? VH : V); g.uniformMatrix4fv(u.M, false, M); g.uniform3fv(u.eye, o.hud ? [0, 0, hudD] : eye); g.uniform3fv(u.col, o.col || [0.03, 0.032, 0.037]); g.uniform3fv(u.emit, o.emit || [0, 0, 0]); g.uniform1f(u.rough, o.rough === undefined ? 0.32 : o.rough); g.uniform1f(u.metal, o.metal || 0); g.uniform1f(u.amb, o.amb === undefined ? G.amb : o.amb); g.uniform1f(u.kind, o.kind || 0); g.uniform1f(u.alpha, a); g.uniform4fv(u.mir, o.hud ? [0, 0, 0, 0] : mir);
      const l = [], c = []; for (let i = 0; i < 3; i++) { const q = !o.hud && G.light[i]; l.push(...(q ? q.p : [0, 0, 99])); c.push(...(q ? q.c : [0, 0, 0])); } g.uniform3fv(u.pl, l); g.uniform3fv(u.pc, c);
      g.enable(g.DEPTH_TEST); g.depthMask(a > 0.99); g.bindVertexArray(m.a); g.drawElements(g.TRIANGLES, m.n, g.UNSIGNED_INT, 0);
    };
    // mode: 0 texture, 1 soft dot, 2 circle line (k is its thickness), 3 beam, 4 plain card, 5 soft shadow
    G.quad = (M, col, a, mode, o = {}) => { if (a <= 0.003 || (pass === 1 && (o.hud || o.noMirror))) return; use(P.quad); const u = P.quad.u; g.uniformMatrix4fv(u.V, false, o.hud ? VH : V); g.uniformMatrix4fv(u.M, false, M); g.uniform4f(u.col, col[0], col[1], col[2], a); g.uniform4fv(u.uv, o.uv || [0, 0, 1, 1]); g.uniform1f(u.mode, mode); g.uniform1f(u.k, o.k || 0.05); g.uniform4fv(u.mir, o.hud ? [0, 0, 0, 0] : mir); if (o.tex) { g.activeTexture(g.TEXTURE0); g.bindTexture(g.TEXTURE_2D, o.tex); } if (o.top) g.disable(g.DEPTH_TEST); else g.enable(g.DEPTH_TEST); g.depthMask(false); g.bindVertexArray(quad); g.drawArrays(g.TRIANGLE_STRIP, 0, 4); };
    G.warm = (names) => names.forEach((n) => iconTex(n)); // draw icons before they are needed
    G.icon = (name, M, col, a = 1, o = {}) => G.quad(M, col, a, 0, { ...o, tex: iconTex(name, o.weight) });
    G.face = (p) => { const z = norm(sub(eye, p)), x = norm(cross([0, 1, 0], z)), y = cross(z, x); return [...x, 0, ...y, 0, ...z, 0, ...p, 1]; };
    G.dot = (p, r, col, a = 1, o) => G.quad(mul(G.face(p), S(r)), col, a, 1, o);
    G.beam = (p, q, w, col, a = 1, o) => { const d = sub(q, p), m = p.map((x, i) => (x + q[i]) / 2), x = norm(d), z = norm(sub(eye, m)), y = norm(cross(z, x)), L = Math.hypot(...d) / 2; G.quad([...x.map((v) => v * L), 0, ...y.map((v) => v * w), 0, ...cross(x, y), 0, ...m, 1], col, a, 3, o); };
    G.hud = (x, y, z = 0) => T(x - 960, 540 - y, z);
    // Text on a matrix whose unit is one pixel (or whatever o.size is measured in). o.each(i, n) gives { p, q } for every letter: in and out.
    G.text = (s, M, o) => { const w = wordTex(s, o.weight || 700), n = w.L.length, off = o.align === 'left' ? 0 : -w.width / 2; w.L.forEach((l, i) => { if (l.c === ' ') return; const e = o.each ? o.each(i, n) : { p: 1, q: 0 }; if (e.p <= 0 || e.q >= 1) return; const u = 1 - e.p, z = o.size, a = Math.min(1, e.p * 2.2) * (1 - e.q); G.quad(mul(M, T((off + l.x) * z, (e.y || 0) * z - u * 0.55 * z + e.q * 0.35 * z, (e.z || 0) * z - u * 2.4 * z + e.q * 1.6 * z), RX(-u * 1.5 + e.q * 0.9), RY((e.r || 0) + u * 0.5), S(l.w * z, w.h * z, 1), T(0, w.up / w.h, 0)), e.col || o.col, a * (o.alpha === undefined ? 1 : o.alpha), 0, { hud: o.hud !== false, top: o.top !== false, uv: l.uv, tex: w.tex, noMirror: o.noMirror }); }); };
    G.width = (s, weight = 700) => wordTex(s, weight).width;
    G.back = (a, b, c = [0.5, 0.5, 0.8, 0.5], tm = 0) => { if (pass === 2) return; use(P.bg); const u = P.bg.u; g.uniform3fv(u.a, a); g.uniform3fv(u.b, b); g.uniform4fv(u.c, c); g.uniform1f(u.tm, tm); g.disable(g.DEPTH_TEST); g.depthMask(false); g.bindVertexArray(quad); g.drawArrays(g.TRIANGLE_STRIP, 0, 4); };
    G.screen = (p) => { const m = V, w = m[3] * p[0] + m[7] * p[1] + m[11] * p[2] + m[15], q = point(m, p); return [q[0] / w * 0.5 + 0.5, q[1] / w * 0.5 + 0.5]; };

    const halton = (i, b) => { let f = 1, r = 0; while (i) { f /= b; r += f * (i % b); i = Math.floor(i / b); } return r; };
    let part = null; const cut = (w, h) => { if (part) { const x = Math.floor(part[0] * w), y = Math.floor(part[1] * h); g.scissor(x, y, Math.ceil(part[2] * w) - x, Math.ceil(part[3] * h) - y); } };
    const full = (p, to, set) => { cut(to ? to.w : W, to ? to.h : H); use(p); g.bindFramebuffer(g.FRAMEBUFFER, to ? to.f : null); g.viewport(0, 0, to ? to.w : W, to ? to.h : H); set(p.u); g.bindVertexArray(quad); g.drawArrays(g.TRIANGLE_STRIP, 0, 4); };
    const bind = (n, t) => { g.activeTexture(g.TEXTURE0 + n); g.bindTexture(g.TEXTURE_2D, t); };
    const glow = (from, limit) => { g.disable(g.BLEND); let src = from; chain.forEach((d, i) => { full(P.down, d, (q) => { bind(0, src.t); g.uniform2f(q.px, 1 / src.w, 1 / src.h); g.uniform1f(q.th, i ? 0 : limit); }); src = d; });
      g.enable(g.BLEND); g.blendFunc(g.ONE, g.ONE); for (let i = chain.length - 1; i > 0; i--) full(P.up, chain[i - 1], (q) => { bind(0, chain[i].t); g.uniform2f(q.px, 1 / chain[i].w, 1 / chain[i].h); g.uniform1f(q.k, 0.92); }); g.disable(g.BLEND); };
    // draw(t, G) records nothing: it runs once per sample. look(t) returns the settings of the final pass.
    G.frame = function (t, draw, look, o = {}) {
      const N = o.samples || 12, shutter = (o.shutter === undefined ? 0.6 : o.shutter) / 60; let shocks = [];
      g.bindFramebuffer(g.FRAMEBUFFER, acc.f); g.clearColor(0, 0, 0, 0); g.clear(g.COLOR_BUFFER_BIT);
      for (let i = 0; i < N; i++) {
        const u = t + (N > 1 ? (i + 0.5) / N - 0.5 : 0) * shutter, jx = (halton(i + 1, 2) - 0.5) * 1.1, jy = (halton(i + 1, 3) - 0.5) * 1.1, ra = Math.sqrt((i + 0.5) / N), an = i * 2.39996;
        G.light = []; G.amb = 0.16; const c = draw.camera(u), z = norm(sub(c.eye, c.at)), roll = c.roll || 0, x0 = norm(cross([0, 1, 0], z)), y0 = cross(z, x0), cr = Math.cos(roll), sr = Math.sin(roll), x = x0.map((v, k) => v * cr + y0[k] * sr), y = y0.map((v, k) => v * cr - x0[k] * sr);
        const lens = c.lens || 0, fd = c.focus || Math.hypot(...sub(c.eye, c.at)), lx = Math.cos(an) * ra * lens, ly = Math.sin(an) * ra * lens; eye = c.eye.map((v, k) => v + x[k] * lx + y[k] * ly);
        const view = [x[0], y[0], z[0], 0, x[1], y[1], z[1], 0, x[2], y[2], z[2], 0, -dot(x, eye), -dot(y, eye), -dot(z, eye), 1], pr = persp(c.fov || 0.7, W / H, 0.05, 200), h = 1 / pr[5], w = 1 / pr[0]; pr[8] = -lx / (fd * w) + jx * 2 / W; pr[9] = -ly / (fd * h) + jy * 2 / H;
        V = mul(pr, view); const ph = persp(0.52, W / H, 50, 9000); ph[8] = jx * 2 / W; ph[9] = jy * 2 / H; VH = mul(ph, T(0, 0, -hudD));
        g.bindFramebuffer(g.FRAMEBUFFER, scene.f); g.viewport(0, 0, W, H); g.depthMask(true); g.clearColor(0, 0, 0, 1); g.clear(g.COLOR_BUFFER_BIT | g.DEPTH_BUFFER_BIT); g.enable(g.BLEND); g.blendFunc(g.ONE, g.ONE_MINUS_SRC_ALPHA); cur = null;
        const floor = draw.mirror && draw.mirror(u); // a glossy floor: everything once upside down, then once as it is
        if (floor) { mir = [1, ...floor]; pass = 1; draw.world(u, G); mir = [0, 0, 0, 0]; pass = 2; G.light = []; g.depthMask(true); g.clear(g.DEPTH_BUFFER_BIT); }
        draw.world(u, G); pass = 0;
        if (i === N >> 1) shocks = (look.shock ? look.shock(t, G) : []);
        g.disable(g.DEPTH_TEST); g.blendFunc(g.ONE, g.ONE); full(P.add, acc, (q) => { bind(0, scene.t); g.uniform1f(q.k, 1 / N); });
      }
      glow(acc, 0.62);
      const L = Object.assign({ bloom: 0.16, ca: 0.0025, vig: 0.75, grain: 0.013, glitch: 0, expo: 1, sat: 1.06, fade: 1 }, look(t));
      full(P.post, null, (q) => { bind(0, acc.t); bind(1, chain[0].t); g.uniform1i(q.tx, 0); g.uniform1i(q.bl, 1); for (const k of ['bloom', 'ca', 'vig', 'grain', 'glitch', 'expo', 'sat', 'fade']) g.uniform1f(q[k], L[k]); g.uniform1f(q.seed, (Math.round(t * 60) % 997) / 10); const s = [...shocks, [0, 0, 9, 0], [0, 0, 9, 0]].slice(0, 2).flat(); g.uniform4fv(q.shock, s); });
      bind(0, null);
    };
    G.shape = shape;
    G.resize = (w, h) => { if (w === W && h === H) return; canvas.width = G.W = W = w; canvas.height = G.H = H = h; allocate(); };
    // One smooth-edged picture of world(G) as seen by c = { eye, at, fov }, for drawing on top of a page.
    // Only the part of the canvas inside box [left, bottom, right, top] (0 to 1) is worked on, which is most of the speed. over(G) adds light on top, anywhere, without glow.
    G.live = function (c, world, bloom = 0.16, box = [0, 0, 1, 1], over) {
      box = box.map((v) => Math.max(0, Math.min(1, v))); if (box[2] <= box[0] || box[3] <= box[1]) return; part = box; g.enable(g.SCISSOR_TEST);
      const z = norm(sub(c.eye, c.at)), x = norm(cross([0, 1, 0], z)), y = cross(z, x); eye = c.eye; G.light = []; G.amb = 0.16;
      V = mul(persp(c.fov, W / H, 0.05, 200), [x[0], y[0], z[0], 0, x[1], y[1], z[1], 0, x[2], y[2], z[2], 0, -dot(x, eye), -dot(y, eye), -dot(z, eye), 1]); cur = null;
      g.bindFramebuffer(g.FRAMEBUFFER, scene.f); g.viewport(0, 0, W, H); cut(W, H); g.depthMask(true); g.clearColor(0, 0, 0, 0); g.clear(g.COLOR_BUFFER_BIT | g.DEPTH_BUFFER_BIT); g.enable(g.BLEND); g.blendFunc(g.ONE, g.ONE_MINUS_SRC_ALPHA); world(G);
      g.disable(g.DEPTH_TEST); if (bloom > 0.001) glow(scene, 0.62);
      full(P.live, null, (q) => { bind(0, scene.t); bind(1, chain[0].t); g.uniform1i(q.tx, 0); g.uniform1i(q.bl, 1); g.uniform1f(q.bloom, bloom); g.uniform4fv(q.box, box); });
      part = null; g.disable(g.SCISSOR_TEST); if (over) { g.enable(g.BLEND); g.blendFunc(g.ONE, g.ONE); over(G); } bind(0, null);
    };
    return G;
  };
  window.M4 = { I, mul, T, S, RX, RY, RZ, point, norm, lin, scale, blend, sub, cross };
})();
