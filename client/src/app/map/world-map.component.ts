import { BATTALION_K, DEPLOY_K, DeployHit, DeployUnit, drawDeployment, drawEffects, FX_MS, MapFx } from './frontline';
import { AfterViewInit, ChangeDetectionStrategy, Component, ElementRef, NgZone, OnDestroy, effect, inject, input, output, signal, untracked, viewChild } from '@angular/core';
import { MapMover, MapRoad, MapTown, drawTraffic } from './traffic';
import { AIRPORTS, project } from './geo';
import { MapData } from '../models';

export interface MapMarker {
  id: string; x: number; y: number; stack: number; label: string; title: string; color: string;
  mine: boolean; selected: boolean; important: boolean;
  affiliation: 'friend' | 'hostile' | 'neutral'; echelon: string; mechanized: boolean;
  /** Close-up war view: the army's divisions, which way it faces, and whether its make-up is known. */
  units?: DeployUnit[]; facing?: [number, number] | null; known?: boolean; strength?: number;
}
export interface MapRoute { id: string; points: string; end: [number, number]; kind: 'move' | 'plan' | 'amphibious'; }
export interface MapLabel { id: string; text: string; d: string; size: number; textLength: number | null; }
export interface StripePattern { id: string; base: string; stripe: string; }
export interface MapPin { id: string; x: number; y: number; kind: string; title: string; fresh: boolean; }
export interface MapBattle { id: string; x: number; y: number; title: string; attackerWon: boolean; }
export interface MapFront { segments: number[]; color: string; }
export interface MapAttack { x1: number; y1: number; x2: number; y2: number; color: string; width: number; }
export interface MapShip { id: string; x: number; y: number; side: 'self' | 'ally' | 'enemy' | 'other'; label: string; count: number; }
export interface MapSite { id: string; x: number; y: number; progress: number; glyph: string; mine: boolean; }
export interface MapIcon { x: number; y: number; glyph: string; }
/** Economic hubs, ports and airbases drawn over the map. */
export interface MapHub { x: number; y: number; kind: 'hub' | 'port' | 'airbase' | 'industry'; size: number; label: string; mine: boolean; }
export interface MapFlow { x1: number; y1: number; x2: number; y2: number; color: string; width: number; }
/** A military base on foreign soil. */
export interface MapBase { x: number; y: number; color: string; label: string; kind: string; mine: boolean; }
export interface MapChoke { id: string; x: number; y: number; name: string; status: 'open' | 'contested' | 'closed'; }

interface View { k: number; tx: number; ty: number; }
interface Geo { path: Path2D; box: [number, number, number, number]; }
interface Glyph { x: number; y: number; a: number; ch: string; }

const PIN_GLYPH: Record<string, string> = {
  military: '⚔', diplomatic: '✦', economic: '$', political: '⚑', disaster: '!', social: '✊', science: '⚛', other: '•',
};
const PIN_FILL: Record<string, string> = { military: '#e8a49a', disaster: '#f0c070', diplomatic: '#a9c6ee', economic: '#b5dfb0' };
const UNIT_SCALE = 1.45;
const AFFIL_FILL = { friend: '#80b4e8', hostile: '#ec8b82', neutral: '#9ed49e' };

/**
 * The world map, drawn on canvas. A base layer (sea, provinces, texture, borders, labels, cities) is
 * rendered once per settled view and reused as a bitmap while zooming or panning; a light overlay
 * (selection, routes, battles, pins, units) is redrawn every frame. Inputs and outputs match the old
 * SVG map so screens did not need to change.
 */
@Component({
  selector: 'wl-world-map',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <canvas #base class="layer"></canvas>
    <canvas #traffic class="layer passive"></canvas>
    <canvas #over class="layer" [class.targeting]="targeting()"></canvas>
    <div class="zoom">
      @if (movers().length) {
        <button type="button" class="traffic" [class.on]="trafficOn()" (click)="toggleTraffic()" [title]="trafficOn() ? 'Hide air and sea traffic' : 'Show air and sea traffic'">✈</button>
      }
      <button type="button" (click)="zoomBy(1.6)" title="Zoom in">+</button>
      <button type="button" (click)="zoomBy(1 / 1.6)" title="Zoom out">−</button>
      <button type="button" (click)="reset()" title="Reset view">⌂</button>
    </div>
  `,
  styles: `
    :host { display: block; position: relative; overflow: hidden; background: #0e1f35; touch-action: none; user-select: none; }
    .layer { position: absolute; inset: 0; width: 100%; height: 100%; display: block; }
    canvas + canvas { cursor: grab; }
    .targeting { cursor: crosshair !important; }
    .zoom { position: absolute; right: 12px; bottom: 12px; display: flex; flex-direction: column; gap: 4px; }
    .zoom button { width: 32px; height: 32px; border-radius: 6px; border: 1px solid #3a4252; background: #19212e; color: #ece3cf;
      font-size: 18px; cursor: pointer; }
    .zoom button:hover { background: #2a3342; }
    .zoom button.traffic { font-size: 14px; opacity: 0.55; } .zoom button.traffic.on { opacity: 1; color: #f4e7c5; }
    .layer.passive { pointer-events: none; }
  `,
})
export class WorldMapComponent implements AfterViewInit, OnDestroy {
  readonly data = input.required<MapData>();
  readonly fills = input<Record<string, string>>({});
  readonly patterns = input<StripePattern[]>([]);
  readonly selectedProvince = input<string | null>(null);
  readonly highlightNation = input<string | null>(null);
  readonly markers = input<MapMarker[]>([]);
  readonly routes = input<MapRoute[]>([]);
  readonly labels = input<MapLabel[]>([]);
  readonly pins = input<MapPin[]>([]);
  readonly battles = input<MapBattle[]>([]);
  readonly fronts = input<MapFront[]>([]);
  readonly attacks = input<MapAttack[]>([]);
  readonly flows = input<MapFlow[]>([]);
  readonly ships = input<MapShip[]>([]);
  readonly sites = input<MapSite[]>([]);
  readonly icons = input<MapIcon[]>([]);
  readonly hubs = input<MapHub[]>([]);
  readonly chokes = input<MapChoke[]>([]);
  /** Towns beyond the map file's cities, roads and rail lines (base layer), and moving planes and ships (own layer). */
  readonly bases = input<MapBase[]>([]);
  readonly towns = input<MapTown[]>([]);
  readonly roads = input<MapRoad[]>([]);
  readonly movers = input<MapMover[]>([]);
  /** Short animations after a month: battles, coups, borders changing hands. */
  readonly effects = input<MapFx[]>([]);
  readonly trafficOn = signal(localStorage.getItem('wl-traffic') !== 'off' && !matchMedia('(prefers-reduced-motion: reduce)').matches);
  readonly targeting = input(false);

  readonly provinceClick = output<string>();
  readonly markerClick = output<string>();
  readonly pinClick = output<string>();
  readonly battleClick = output<string>();
  readonly fleetClick = output<string>();
  readonly hover = output<string | null>();

  private readonly zone = inject(NgZone);
  private readonly host = inject(ElementRef<HTMLElement>);
  private readonly baseRef = viewChild.required<ElementRef<HTMLCanvasElement>>('base');
  private readonly overRef = viewChild.required<ElementRef<HTMLCanvasElement>>('over');
  private readonly trafficRef = viewChild.required<ElementRef<HTMLCanvasElement>>('traffic');
  private trafficFrame = 0;
  private trafficLast = 0;
  private fxStart = 0;
  private deployHits: DeployHit[] = [];

  private view: View = { k: 1, tx: 0, ty: 0 };
  private target: View = { k: 1, tx: 0, ty: 0 };
  /** The view the cached base bitmap was rendered at. */
  private cacheView: View | null = null;
  private cache = document.createElement('canvas');
  private w = 0; private h = 0; private dpr = 1;
  private provinces = new Map<string, Geo>();
  private countries = new Map<string, Path2D>();
  private glyphCache = new Map<string, Glyph[]>();
  private patternCache = new Map<string, CanvasPattern>();
  private texture: HTMLCanvasElement | null = makeTexture();
  private hovered: string | null = null;
  private frame = 0;
  private baseDirty = true;
  private moving = false;
  private settleTimer: ReturnType<typeof setTimeout> | undefined;
  private resize?: ResizeObserver;
  private listeners: (() => void)[] = [];
  private drag: { x: number; y: number; tx: number; ty: number; moved: boolean; id: number } | null = null;
  private hitCtx = document.createElement('canvas').getContext('2d')!;

  constructor() {
    // Geometry: build Path2D objects once per map.
    effect(() => {
      const d = this.data();
      this.provinces.clear(); this.countries.clear(); this.glyphCache.clear();
      for (const p of d.provinces) this.provinces.set(p.id, { path: new Path2D(p.d), box: bbox(p.d) });
      for (const c of d.countries) this.countries.set(c.c, new Path2D(c.d));
      this.invalidate();
    });
    // Anything drawn on the base layer.
    effect(() => { this.fills(); this.patterns(); this.labels(); this.towns(); this.roads(); this.patternCache.clear(); this.invalidate(); });
    // Traffic runs on its own canvas and clock.
    effect(() => {
      const on = this.trafficOn() && this.movers().length > 0;
      const fx = this.effects().length > 0;
      untracked(() => {
        if (fx) this.fxStart = performance.now();
        on || fx ? this.startTraffic() : this.stopTraffic();
      });
    });
    // Overlay-only inputs.
    effect(() => { this.selectedProvince(); this.highlightNation(); this.markers(); this.routes(); this.pins(); this.battles(); this.fronts(); this.attacks(); this.flows(); this.chokes(); this.bases(); this.ships(); this.sites(); this.icons(); this.hubs(); this.request(); });
  }

  ngAfterViewInit() {
    const measure = () => {
      const r = this.host.nativeElement.getBoundingClientRect();
      this.dpr = Math.min(2, window.devicePixelRatio || 1);
      this.w = r.width; this.h = r.height;
      for (const c of [this.baseRef().nativeElement, this.overRef().nativeElement, this.trafficRef().nativeElement, this.cache]) {
        c.width = Math.max(1, Math.round(r.width * this.dpr));
        c.height = Math.max(1, Math.round(r.height * this.dpr));
      }
      this.invalidate();
    };
    this.resize = new ResizeObserver(measure);
    this.resize.observe(this.host.nativeElement);
    measure();

    this.zone.runOutsideAngular(() => {
      const el = this.host.nativeElement as HTMLElement;
      const on = <K extends keyof HTMLElementEventMap>(type: K, fn: (e: HTMLElementEventMap[K]) => void, opts?: AddEventListenerOptions) => {
        el.addEventListener(type, fn as EventListener, opts);
        this.listeners.push(() => el.removeEventListener(type, fn as EventListener));
      };
      on('wheel', e => this.onWheel(e), { passive: false });
      on('pointerdown', e => this.onDown(e));
      on('pointermove', e => this.onMove(e));
      on('pointerup', e => this.onUp(e));
      on('pointerleave', () => { this.hovered = null; this.request(); this.zone.run(() => this.hover.emit(null)); });
    });
  }

  ngOnDestroy() {
    this.resize?.disconnect();
    cancelAnimationFrame(this.frame);
    this.stopTraffic();
    clearTimeout(this.settleTimer);
    this.listeners.forEach(off => off());
  }

  // ------------------------------------------------------------------ public view controls

  toggleTraffic() {
    this.trafficOn.update(v => !v);
    localStorage.setItem('wl-traffic', this.trafficOn() ? 'on' : 'off');
  }

  private startTraffic() {
    if (this.trafficFrame) return;
    this.zone.runOutsideAngular(() => {
      const tick = (t: number) => {
        this.trafficFrame = requestAnimationFrame(tick);
        if (t - this.trafficLast < 33) return; // about 30 frames a second is plenty
        this.trafficLast = t;
        const fxLive = this.effects().length > 0 && t - this.fxStart < FX_MS;
        if (!fxLive && !(this.trafficOn() && this.movers().length > 0)) { this.stopTraffic(); return; }
        this.renderTraffic(t);
      };
      this.trafficFrame = requestAnimationFrame(tick);
    });
  }
  private stopTraffic() {
    cancelAnimationFrame(this.trafficFrame);
    this.trafficFrame = 0;
    const c = this.trafficRef?.()?.nativeElement;
    c?.getContext('2d')?.clearRect(0, 0, c.width, c.height);
  }
  private renderTraffic(now: number) {
    if (!this.w) return;
    const ctx = this.trafficRef().nativeElement.getContext('2d')!;
    ctx.setTransform(1, 0, 0, 1, 0, 0);
    ctx.clearRect(0, 0, ctx.canvas.width, ctx.canvas.height);
    ctx.setTransform(this.dpr, 0, 0, this.dpr, 0, 0);
    const { u } = this.fit();
    if (this.trafficOn()) drawTraffic(ctx, this.movers(), now, (x, y) => this.toScreen(x, y), this.w, this.h, this.view.k * u);
    if (this.effects().length && now - this.fxStart < FX_MS) drawEffects(ctx, this.effects(), now - this.fxStart, (x, y) => this.toScreen(x, y), this.w, this.h);
  }

  zoomBy(f: number) { this.zoomAt(f, this.data().width / 2, this.data().height / 2); }
  reset() { this.target = { k: 1, tx: 0, ty: 0 }; this.animate(); }
  focus(x: number, y: number, k = 4) {
    this.target = { k, tx: this.data().width / 2 - x * k, ty: this.data().height / 2 - y * k };
    this.animate();
  }

  // ------------------------------------------------------------------ coordinates

  /** CSS pixels per map unit at zoom 1, and the letterbox offset. */
  private fit() {
    const u = Math.min(this.w / this.data().width, this.h / this.data().height) || 0.4;
    return { u, ox: (this.w - u * this.data().width) / 2, oy: (this.h - u * this.data().height) / 2 };
  }
  /** Client pixel → viewBox units (before zoom). */
  private toView(clientX: number, clientY: number) {
    const r = this.host.nativeElement.getBoundingClientRect();
    const { u, ox, oy } = this.fit();
    return { x: (clientX - r.left - ox) / u, y: (clientY - r.top - oy) / u };
  }
  /** Client pixel → map units. */
  private toMap(clientX: number, clientY: number) {
    const v = this.toView(clientX, clientY);
    return { x: (v.x - this.view.tx) / this.view.k, y: (v.y - this.view.ty) / this.view.k };
  }
  /** Canvas transform (device pixels) that draws map units at view v. */
  private matrix(v: View): [number, number, number, number, number, number] {
    const { u, ox, oy } = this.fit();
    const s = u * v.k * this.dpr;
    return [s, 0, 0, s, (ox + u * v.tx) * this.dpr, (oy + u * v.ty) * this.dpr];
  }
  private toScreen(x: number, y: number, v = this.view) {
    const { u, ox, oy } = this.fit();
    return { x: ox + u * (v.k * x + v.tx), y: oy + u * (v.k * y + v.ty) };
  }

  // ------------------------------------------------------------------ frame scheduling

  private invalidate() { this.baseDirty = true; this.request(); }
  private request() {
    if (this.frame) return;
    this.zone.runOutsideAngular(() => (this.frame = requestAnimationFrame(() => { this.frame = 0; this.draw(); })));
  }

  private animate() {
    this.moving = true;
    const step = () => {
      const t = this.target, v = this.view, f = 0.28;
      v.k += (t.k - v.k) * f; v.tx += (t.tx - v.tx) * f; v.ty += (t.ty - v.ty) * f;
      const done = Math.abs(v.k - t.k) < 0.002 * t.k && Math.abs(v.tx - t.tx) < 0.3 && Math.abs(v.ty - t.ty) < 0.3;
      if (done) { this.view = { ...t }; this.settle(); }
      this.draw();
      if (!done) this.zone.runOutsideAngular(() => (this.frame = requestAnimationFrame(step)));
      else this.frame = 0;
    };
    cancelAnimationFrame(this.frame);
    this.zone.runOutsideAngular(() => (this.frame = requestAnimationFrame(step)));
  }

  /** When motion stops, re-render the base at full quality shortly after. */
  private settle(ms = 90) {
    clearTimeout(this.settleTimer);
    this.settleTimer = setTimeout(() => { this.moving = false; this.invalidate(); }, ms);
  }

  private zoomAt(factor: number, sx: number, sy: number) {
    const t = this.target;
    const k1 = Math.min(40, Math.max(1, t.k * factor));
    const f = k1 / t.k;
    this.target = k1 === 1 ? { k: 1, tx: 0, ty: 0 } : { k: k1, tx: sx - (sx - t.tx) * f, ty: sy - (sy - t.ty) * f };
    this.animate();
  }

  // ------------------------------------------------------------------ drawing

  private draw() {
    if (!this.w) return;
    const base = this.baseRef().nativeElement.getContext('2d')!;
    if (this.baseDirty && !this.moving) {
      this.renderBase(this.cache.getContext('2d')!, this.view);
      this.cacheView = { ...this.view };
      this.baseDirty = false;
    }
    // Blit the cached base, scaled/shifted from the view it was rendered at to the live view.
    base.setTransform(1, 0, 0, 1, 0, 0);
    base.fillStyle = '#0e1f35';
    base.fillRect(0, 0, base.canvas.width, base.canvas.height);
    const c = this.cacheView ?? this.view;
    const r = this.view.k / c.k;
    const { u, ox, oy } = this.fit();
    const dx = (ox * (1 - r) + u * (this.view.tx - r * c.tx)) * this.dpr;
    const dy = (oy * (1 - r) + u * (this.view.ty - r * c.ty)) * this.dpr;
    base.imageSmoothingEnabled = true;
    base.drawImage(this.cache, dx, dy, this.cache.width * r, this.cache.height * r);
    this.renderOverlay();
  }

  private renderBase(ctx: CanvasRenderingContext2D, v: View) {
    const d = this.data();
    const { u } = this.fit();
    const px = 1 / (v.k * u); // map units per CSS pixel
    ctx.setTransform(1, 0, 0, 1, 0, 0);
    ctx.fillStyle = '#0e1f35';
    ctx.fillRect(0, 0, ctx.canvas.width, ctx.canvas.height);
    ctx.setTransform(...this.matrix(v));

    // Sea.
    const sea = ctx.createRadialGradient(d.width / 2, d.height * 0.45, 0, d.width / 2, d.height * 0.45, d.width * 0.6);
    sea.addColorStop(0, '#1d3a5c'); sea.addColorStop(1, '#0e1f35');
    ctx.fillStyle = sea;
    ctx.fillRect(-d.width, -d.height, d.width * 3, d.height * 3);

    // Visible window in map units, to skip off-screen work.
    const tl = { x: (-this.fit().ox / u - v.tx) / v.k, y: (-this.fit().oy / u - v.ty) / v.k };
    const win = [tl.x, tl.y, tl.x + this.w / u / v.k, tl.y + this.h / u / v.k];
    const visible = (b: [number, number, number, number]) => b[2] >= win[0] && b[0] <= win[2] && b[3] >= win[1] && b[1] <= win[3];

    // Coast glow.
    ctx.lineJoin = 'round';
    ctx.strokeStyle = 'rgba(127, 178, 214, 0.26)';
    ctx.lineWidth = 5 * px;
    for (const p of this.countries.values()) ctx.stroke(p);

    // Provinces.
    const fills = this.fills();
    ctx.lineWidth = 0.6 * px;
    ctx.strokeStyle = 'rgba(20, 22, 30, 0.22)';
    for (const [id, g] of this.provinces) {
      if (!visible(g.box)) continue;
      ctx.fillStyle = this.fillFor(ctx, fills[id]);
      ctx.fill(g.path);
      ctx.stroke(g.path);
    }

    // Paper grain.
    if (this.texture) {
      const pat = ctx.createPattern(this.texture, 'repeat');
      if (pat) {
        ctx.globalAlpha = 0.55;
        ctx.fillStyle = pat;
        ctx.fillRect(Math.max(0, win[0]), Math.max(0, win[1]), Math.min(d.width, win[2]) - Math.max(0, win[0]), Math.min(d.height, win[3]) - Math.max(0, win[1]));
        ctx.globalAlpha = 1;
      }
    }

    // Country borders.
    ctx.strokeStyle = 'rgba(22, 20, 30, 0.78)';
    ctx.lineWidth = 1.3 * px;
    for (const p of this.countries.values()) ctx.stroke(p);

    // Province names when close.
    if (v.k >= 7) {
      ctx.font = `italic ${9 * px}px Georgia, serif`;
      ctx.textAlign = 'center';
      ctx.fillStyle = 'rgba(255, 255, 255, 0.55)';
      for (const p of d.provinces) if (p.x >= win[0] && p.x <= win[2] && p.y >= win[1] && p.y <= win[3]) ctx.fillText(p.n, p.x, p.y);
    }

    // Roads and railways, under the cities. Motorways and rail appear first; local roads only up close.
    const z = v.k * u;
    if (z >= 1.25 && this.roads().length) {
      ctx.lineCap = 'round';
      const inWin = (r: MapRoad) => Math.max(r.x1, r.x2) >= win[0] && Math.min(r.x1, r.x2) <= win[2] && Math.max(r.y1, r.y2) >= win[1] && Math.min(r.y1, r.y2) <= win[3];
      const stroke = (pred: (r: MapRoad) => boolean, style: string, width: number, dash: number[] = []) => {
        ctx.beginPath();
        for (const r of this.roads()) if (pred(r) && inWin(r)) { ctx.moveTo(r.x1, r.y1); ctx.lineTo(r.x2, r.y2); }
        ctx.setLineDash(dash.map(x => x * px)); ctx.strokeStyle = style; ctx.lineWidth = width * px; ctx.stroke();
      };
      const fade = Math.min(1, (z - 1.25) / 0.8);
      if (z >= 2.6) stroke(r => r.kind === 'road' && !r.cut, `rgba(230, 214, 180, ${0.32 * fade})`, 0.9);
      stroke(r => r.kind === 'rail' && !r.cut, `rgba(20, 22, 30, ${0.55 * fade})`, 2.1);
      stroke(r => r.kind === 'rail' && !r.cut, `rgba(235, 235, 235, ${0.6 * fade})`, 1.1, [3, 3]);
      stroke(r => r.kind === 'motorway' && !r.cut, `rgba(25, 20, 10, ${0.45 * fade})`, 2.6);
      stroke(r => r.kind === 'motorway' && !r.cut, `rgba(240, 196, 110, ${0.75 * fade})`, 1.4);
      // Lines through occupied ground are cut: red and broken.
      stroke(r => r.cut && (r.kind !== 'road' || z >= 2.6), `rgba(220, 90, 80, ${0.7 * fade})`, 1.4, [2, 4]);
      ctx.setLineDash([]);
    }

    // Airports, up close.
    if (z >= 3 && this.towns().length) {
      ctx.font = '9px system-ui, sans-serif'; ctx.textAlign = 'center';
      for (const [, lon, lat] of AIRPORTS) {
        const [x, y] = project(lon, lat);
        if (x < win[0] || x > win[2] || y < win[1] || y > win[3]) continue;
        ctx.save(); ctx.translate(x, y); ctx.scale(px, px);
        ctx.beginPath(); ctx.arc(7, 7, 5.5, 0, Math.PI * 2); ctx.fillStyle = 'rgba(20, 32, 52, 0.85)'; ctx.fill();
        ctx.fillStyle = 'rgba(235, 240, 250, 0.95)'; ctx.fillText('\u2708', 7, 10.2);
        ctx.restore();
      }
    }

    // Towns, after the major cities appear.
    if (z >= 2.2) {
      ctx.font = '8.5px Georgia, serif';
      ctx.textAlign = 'left';
      for (const t of this.towns()) {
        if ((t.tier === 3 && z < 3.4) || t.x < win[0] || t.x > win[2] || t.y < win[1] || t.y > win[3]) continue;
        ctx.save(); ctx.translate(t.x, t.y); ctx.scale(px, px);
        ctx.beginPath(); ctx.arc(0, 0, t.tier === 2 ? 2.2 : 1.6, 0, Math.PI * 2);
        ctx.fillStyle = 'rgba(255,255,255,0.8)'; ctx.fill(); ctx.strokeStyle = 'rgba(0,0,0,0.5)'; ctx.lineWidth = 0.7; ctx.stroke();
        if (z >= (t.tier === 2 ? 2.6 : 4.2)) {
          ctx.lineWidth = 2.2; ctx.strokeStyle = 'rgba(0,0,0,0.45)'; ctx.strokeText(t.n, 4.5, 3);
          ctx.fillStyle = 'rgba(255,255,255,0.68)'; ctx.fillText(t.n, 4.5, 3);
        }
        ctx.restore();
      }
    }

    // Cities (fixed screen size).
    const cities = (d.cities ?? []).filter(c => z >= 1.6 || (z >= 0.7 && c.cap));
    const names = z >= 1.1;
    for (const c of cities) {
      if (c.x < win[0] || c.x > win[2] || c.y < win[1] || c.y > win[3]) continue;
      ctx.save();
      ctx.translate(c.x, c.y);
      ctx.scale(px, px);
      if (c.cap) {
        ctx.beginPath();
        star(ctx, 5, 2.1);
        ctx.fillStyle = 'rgba(255,255,255,0.88)'; ctx.fill();
        ctx.strokeStyle = 'rgba(0,0,0,0.45)'; ctx.lineWidth = 0.8; ctx.stroke();
      } else {
        ctx.beginPath(); ctx.moveTo(0, -3.2); ctx.lineTo(3.2, 0); ctx.lineTo(0, 3.2); ctx.lineTo(-3.2, 0); ctx.closePath();
        ctx.strokeStyle = 'rgba(255,255,255,0.75)'; ctx.lineWidth = 1.1; ctx.stroke();
      }
      if (names) {
        ctx.font = `${c.cap ? '600 ' : ''}9.5px Georgia, serif`;
        ctx.textAlign = 'left';
        ctx.lineWidth = 2.4; ctx.strokeStyle = 'rgba(0,0,0,0.45)';
        ctx.strokeText(c.n, 6, 3.5);
        ctx.fillStyle = c.cap ? 'rgba(255,255,255,0.92)' : 'rgba(255,255,255,0.74)';
        ctx.fillText(c.n, 6, 3.5);
      }
      ctx.restore();
    }

    // Nation labels along their curves.
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    for (const l of this.labels()) {
      const screen = l.size * z;
      if (screen < 7) continue;
      const glyphs = this.glyphs(ctx, l);
      if (!glyphs.length) continue;
      const g0 = glyphs[0], g1 = glyphs[glyphs.length - 1];
      if (Math.max(g0.x, g1.x) < win[0] - l.size || Math.min(g0.x, g1.x) > win[2] + l.size) continue;
      ctx.globalAlpha = screen > 90 ? Math.max(0.25, 1 - (screen - 90) / 160) : 1;
      ctx.font = `700 ${l.size}px Georgia, 'Times New Roman', serif`;
      ctx.lineWidth = l.size * 0.14;
      ctx.strokeStyle = 'rgba(30, 26, 40, 0.55)';
      ctx.fillStyle = 'rgba(250, 246, 236, 0.92)';
      for (const gl of glyphs) {
        ctx.save(); ctx.translate(gl.x, gl.y); ctx.rotate(gl.a);
        ctx.strokeText(gl.ch, 0, 0);
        ctx.fillText(gl.ch, 0, 0);
        ctx.restore();
      }
    }
    ctx.globalAlpha = 1;
    ctx.textBaseline = 'alphabetic';
  }

  private renderOverlay() {
    const ctx = this.overRef().nativeElement.getContext('2d')!;
    ctx.setTransform(1, 0, 0, 1, 0, 0);
    ctx.clearRect(0, 0, ctx.canvas.width, ctx.canvas.height);
    const v = this.view;
    const { u } = this.fit();
    const px = 1 / (v.k * u);

    // Map-space highlights.
    ctx.setTransform(...this.matrix(v));
    ctx.lineJoin = 'round';
    const hl = this.highlightNation() ? this.countries.get(this.highlightNation()!) : null;
    if (hl) { ctx.strokeStyle = '#f4e7c5'; ctx.lineWidth = 2.2 * px; ctx.stroke(hl); }
    const hov = this.hovered ? this.provinces.get(this.hovered) : null;
    if (hov) { ctx.fillStyle = 'rgba(255,255,255,0.14)'; ctx.fill(hov.path); }
    const sel = this.selectedProvince() ? this.provinces.get(this.selectedProvince()!) : null;
    if (sel) {
      ctx.fillStyle = 'rgba(255, 224, 138, 0.14)'; ctx.fill(sel.path);
      ctx.strokeStyle = '#ffe08a'; ctx.lineWidth = 2 * px; ctx.stroke(sel.path);
    }

    // Front lines along the real borders between warring sides.
    ctx.lineCap = 'round';
    for (const f of this.fronts()) {
      const s = f.segments;
      ctx.beginPath();
      for (let i = 0; i + 3 < s.length; i += 4) { ctx.moveTo(s[i], s[i + 1]); ctx.lineTo(s[i + 2], s[i + 3]); }
      ctx.strokeStyle = 'rgba(10, 8, 12, 0.75)'; ctx.lineWidth = 6.5 * px; ctx.stroke();
      ctx.strokeStyle = f.color; ctx.lineWidth = 3.6 * px; ctx.stroke();
      ctx.setLineDash([2 * px, 5 * px]); ctx.strokeStyle = 'rgba(255, 240, 220, 0.8)'; ctx.lineWidth = 1.2 * px; ctx.stroke();
      ctx.setLineDash([]);
    }

    // Everything else is drawn in screen space at a fixed size.
    ctx.setTransform(this.dpr, 0, 0, this.dpr, 0, 0);

    // Resource icons, only when zoomed in far enough to read them.
    if (this.view.k >= 2.2) {
      ctx.textAlign = 'center';
      ctx.font = `${Math.min(18, 9 + this.view.k * 1.2)}px system-ui, "Segoe UI Emoji", sans-serif`;
      const w = this.host.nativeElement.clientWidth, h = this.host.nativeElement.clientHeight;
      for (const ic of this.icons()) {
        const s = this.toScreen(ic.x, ic.y);
        if (s.x < -20 || s.y < -20 || s.x > w + 20 || s.y > h + 20) continue;
        ctx.fillText(ic.glyph, s.x, s.y + 5);
      }
    }

    // Trade flows: soft bowed arcs between capitals, width by value.
    for (const f of this.flows()) {
      const p0 = this.toScreen(f.x1, f.y1), p1 = this.toScreen(f.x2, f.y2);
      const dx = p1.x - p0.x, dy = p1.y - p0.y, len = Math.hypot(dx, dy);
      if (len < 6) continue;
      const nx = -dy / len, ny = dx / len, bow = Math.min(len * 0.22, 120);
      ctx.beginPath(); ctx.moveTo(p0.x, p0.y);
      ctx.quadraticCurveTo((p0.x + p1.x) / 2 + nx * bow, (p0.y + p1.y) / 2 + ny * bow, p1.x, p1.y);
      ctx.lineCap = 'round';
      ctx.strokeStyle = 'rgba(8, 10, 16, 0.45)'; ctx.lineWidth = f.width + 2; ctx.stroke();
      ctx.globalAlpha = 0.72; ctx.strokeStyle = f.color; ctx.lineWidth = f.width; ctx.stroke(); ctx.globalAlpha = 1;
    }
    // Chokepoints: diamonds coloured by status.
    ctx.textAlign = 'left';
    for (const c of this.chokes()) {
      const s = this.toScreen(c.x, c.y);
      const col = c.status === 'closed' ? '#e0483c' : c.status === 'contested' ? '#f0b040' : '#4fd08a';
      ctx.beginPath(); ctx.moveTo(s.x, s.y - 8); ctx.lineTo(s.x + 8, s.y); ctx.lineTo(s.x, s.y + 8); ctx.lineTo(s.x - 8, s.y); ctx.closePath();
      ctx.fillStyle = col; ctx.fill(); ctx.strokeStyle = '#10141d'; ctx.lineWidth = 1.6; ctx.stroke();
      ctx.font = '600 11px system-ui, sans-serif';
      ctx.lineWidth = 3; ctx.strokeStyle = 'rgba(10,14,22,0.9)'; ctx.strokeText(c.name, s.x + 11, s.y + 4);
      ctx.fillStyle = '#f4e7c5'; ctx.fillText(c.name, s.x + 11, s.y + 4);
    }

    // Attack arrows: bowed, tapered, with a solid head.
    for (const a of this.attacks()) {
      const p0 = this.toScreen(a.x1, a.y1), p1 = this.toScreen(a.x2, a.y2);
      const dx = p1.x - p0.x, dy = p1.y - p0.y, len = Math.hypot(dx, dy);
      if (len < 14) continue;
      const nx = -dy / len, ny = dx / len, bow = len * 0.15;
      const cx = (p0.x + p1.x) / 2 + nx * bow, cy = (p0.y + p1.y) / 2 + ny * bow;
      const head = Math.min(len * 0.4, a.width * 2.6 + 6);
      const tx = p1.x - cx, ty = p1.y - cy, tl = Math.hypot(tx, ty) || 1;
      const ux = tx / tl, uy = ty / tl;
      const ex = p1.x - ux * head * 0.8, ey = p1.y - uy * head * 0.8;
      ctx.lineCap = 'round';
      ctx.beginPath(); ctx.moveTo(p0.x, p0.y); ctx.quadraticCurveTo(cx, cy, ex, ey);
      ctx.strokeStyle = 'rgba(0,0,0,0.55)'; ctx.lineWidth = a.width + 3; ctx.stroke();
      ctx.strokeStyle = a.color; ctx.lineWidth = a.width; ctx.stroke();
      ctx.beginPath();
      ctx.moveTo(p1.x, p1.y);
      ctx.lineTo(ex - uy * head * 0.6, ey + ux * head * 0.6);
      ctx.lineTo(ex + uy * head * 0.6, ey - ux * head * 0.6);
      ctx.closePath();
      ctx.fillStyle = a.color; ctx.fill();
      ctx.strokeStyle = 'rgba(0,0,0,0.55)'; ctx.lineWidth = 1.5; ctx.stroke();
    }

    for (const r of this.routes()) {
      const pts = r.points.split(' ').map(p => p.split(',').map(Number)).map(([x, y]) => this.toScreen(x, y));
      ctx.beginPath();
      pts.forEach((p, i) => (i ? ctx.lineTo(p.x, p.y) : ctx.moveTo(p.x, p.y)));
      ctx.lineCap = 'round';
      ctx.setLineDash(r.kind === 'plan' ? [8, 5] : r.kind === 'amphibious' ? [2, 4] : [6, 4]);
      ctx.lineWidth = r.kind === 'plan' ? 3.2 : 2.4;
      ctx.strokeStyle = r.kind === 'plan' ? '#ffd34d' : r.kind === 'amphibious' ? '#7fd3ff' : '#f4e7c5';
      ctx.stroke();
      ctx.setLineDash([]);
      const e = this.toScreen(r.end[0], r.end[1]);
      ctx.beginPath(); ctx.arc(e.x, e.y, 4, 0, Math.PI * 2);
      ctx.fillStyle = ctx.strokeStyle; ctx.fill();
      ctx.strokeStyle = '#1b1408'; ctx.lineWidth = 1.2; ctx.stroke();
    }

    ctx.textAlign = 'center';
    for (const b of this.battles()) {
      const s = this.toScreen(b.x, b.y);
      ctx.beginPath(); ctx.arc(s.x, s.y, 13, 0, Math.PI * 2); ctx.fillStyle = 'rgba(255,120,60,0.25)'; ctx.fill();
      ctx.beginPath(); ctx.arc(s.x, s.y, 9, 0, Math.PI * 2);
      ctx.fillStyle = b.attackerWon ? '#7a2e86' : '#b5372c'; ctx.fill();
      ctx.strokeStyle = '#fff2d9'; ctx.lineWidth = 1.5; ctx.stroke();
      ctx.font = '700 11px system-ui, sans-serif'; ctx.fillStyle = '#fff'; ctx.fillText('⚔', s.x, s.y + 4);
    }

    for (const p of this.pins()) {
      const s = this.toScreen(p.x, p.y);
      ctx.beginPath(); ctx.arc(s.x, s.y, p.fresh ? 11 : 9.5, 0, Math.PI * 2); ctx.fillStyle = 'rgba(244,231,197,0.25)'; ctx.fill();
      ctx.beginPath(); ctx.arc(s.x, s.y, 7.5, 0, Math.PI * 2);
      ctx.fillStyle = PIN_FILL[p.kind] ?? '#f4e7c5'; ctx.fill();
      ctx.strokeStyle = '#2a2116'; ctx.lineWidth = 1.2; ctx.stroke();
      ctx.font = '700 9px system-ui, sans-serif'; ctx.fillStyle = '#2a2116'; ctx.fillText(PIN_GLYPH[p.kind] ?? '•', s.x, s.y + 3.2);
    }

    // Economic hubs glow gold, sized by output; ports and airbases get small badges when zoomed in.
    {
      const k = this.view.k;
      for (const h of this.hubs()) {
        if (h.kind !== 'hub' && k < 1.8) continue;
        if (h.kind === 'industry' && k < 2.6) continue;
        const s = this.toScreen(h.x, h.y);
        if (h.kind === 'hub') {
          const r = 3 + h.size * 7 * Math.min(1.6, 0.6 + k * 0.25);
          const grad = ctx.createRadialGradient(s.x, s.y, 0, s.x, s.y, r * 2.2);
          grad.addColorStop(0, 'rgba(255, 214, 110, 0.55)'); grad.addColorStop(1, 'rgba(255, 214, 110, 0)');
          ctx.fillStyle = grad; ctx.beginPath(); ctx.arc(s.x, s.y, r * 2.2, 0, Math.PI * 2); ctx.fill();
          ctx.beginPath(); ctx.arc(s.x, s.y, Math.max(2.2, r * 0.45), 0, Math.PI * 2);
          ctx.fillStyle = h.mine ? '#ffd76a' : '#f2c14e'; ctx.fill(); ctx.strokeStyle = 'rgba(40, 28, 8, 0.9)'; ctx.lineWidth = 1.2; ctx.stroke();
          if (k >= 2.2 && h.label) {
            ctx.font = '600 10px system-ui, sans-serif'; ctx.textAlign = 'center';
            ctx.lineWidth = 3; ctx.strokeStyle = 'rgba(10,14,22,0.85)'; ctx.strokeText(h.label, s.x, s.y - r * 0.6 - 6);
            ctx.fillStyle = '#ffe29a'; ctx.fillText(h.label, s.x, s.y - r * 0.6 - 6);
          }
        } else {
          const glyph = h.kind === 'port' ? '\u2693' : h.kind === 'airbase' ? '\u2708' : '\u{1F3ED}';
          const dx = h.kind === 'port' ? -12 : h.kind === 'airbase' ? 12 : 0, dy = h.kind === 'industry' ? -12 : 10;
          ctx.beginPath(); ctx.arc(s.x + dx, s.y + dy, 7, 0, Math.PI * 2);
          ctx.fillStyle = h.mine ? 'rgba(30, 50, 90, 0.92)' : 'rgba(40, 40, 50, 0.85)'; ctx.fill();
          ctx.strokeStyle = h.mine ? '#80c8ff' : '#a89f8a'; ctx.lineWidth = 1; ctx.stroke();
          ctx.font = '9px system-ui, "Segoe UI Emoji", sans-serif'; ctx.textAlign = 'center'; ctx.fillStyle = '#fff';
          ctx.fillText(glyph, s.x + dx, s.y + dy + 3);
          if (h.size > 1 && k >= 2.4) { ctx.font = '700 8px system-ui, sans-serif'; ctx.fillStyle = '#f4e7c5'; ctx.fillText(String(h.size), s.x + dx + 7, s.y + dy - 5); }
        }
      }
    }

    // Construction sites: a crane with a progress ring.
    ctx.textAlign = 'center';
    for (const site of this.sites()) {
      if (!site.mine && this.view.k < 1.6) continue;
      const s = this.toScreen(site.x, site.y);
      ctx.beginPath(); ctx.arc(s.x, s.y, 9, 0, Math.PI * 2); ctx.fillStyle = 'rgba(20, 24, 34, 0.85)'; ctx.fill();
      ctx.beginPath(); ctx.arc(s.x, s.y, 9, -Math.PI / 2, -Math.PI / 2 + Math.PI * 2 * site.progress);
      ctx.strokeStyle = site.mine ? '#f2c14e' : '#a89f8a'; ctx.lineWidth = 2.5; ctx.stroke();
      ctx.font = '10px system-ui, "Segoe UI Emoji", sans-serif'; ctx.fillStyle = '#fff'; ctx.fillText(site.glyph, s.x, s.y + 3.5);
    }

    // Fleets: APP-6 style sea-surface frames (circle friendly, diamond hostile, square neutral).
    for (const f of this.ships()) {
      const s = this.toScreen(f.x, f.y);
      const fill = f.side === 'self' || f.side === 'ally' ? '#80c8ff' : f.side === 'enemy' ? '#ff8080' : '#aaffaa';
      ctx.beginPath();
      if (f.side === 'enemy') { ctx.moveTo(s.x, s.y - 13); ctx.lineTo(s.x + 13, s.y); ctx.lineTo(s.x, s.y + 13); ctx.lineTo(s.x - 13, s.y); ctx.closePath(); }
      else if (f.side === 'other') ctx.rect(s.x - 10, s.y - 10, 20, 20);
      else ctx.arc(s.x, s.y, 11, 0, Math.PI * 2);
      ctx.fillStyle = fill; ctx.fill(); ctx.strokeStyle = '#0b0f18'; ctx.lineWidth = 1.6; ctx.stroke();
      // hull glyph
      ctx.beginPath(); ctx.moveTo(s.x - 7, s.y + 1); ctx.lineTo(s.x + 7, s.y + 1); ctx.lineTo(s.x + 4.5, s.y + 5); ctx.lineTo(s.x - 4.5, s.y + 5); ctx.closePath();
      ctx.fillStyle = '#0b0f18'; ctx.fill();
      ctx.fillRect(s.x - 1.5, s.y - 5, 3, 6); ctx.fillRect(s.x - 5, s.y - 1, 10, 2);
      ctx.font = '600 10px system-ui, sans-serif';
      ctx.lineWidth = 3; ctx.strokeStyle = 'rgba(10,14,22,0.9)';
      const t = `${f.label} \u00b7 ${f.count}`;
      ctx.strokeText(t, s.x, s.y + 24); ctx.fillStyle = '#f4e7c5'; ctx.fillText(t, s.x, s.y + 24);
    }

    // Close in, armies deploy into divisions along their front; closer still, into battalions.
    this.deployHits = [];
    const deploy = true; // only the army in detailed view carries units, so this stays cheap
    for (const m of this.visibleMarkers()) {
      if (deploy && m.units?.length) {
        const s = this.toScreen(m.x, m.y);
        const o = m.stack * 26;
        this.deployHits.push(...drawDeployment(ctx, m, s.x - (m.facing?.[1] ?? 0) * o, s.y + (m.facing?.[0] ?? 1) * o, this.view.k >= DEPLOY_K));
        continue;
      }
      const s = this.unitScreen(m);
      drawUnit(ctx, s.x, s.y, UNIT_SCALE, m);
    }
    // Foreign military bases: a small shield in the owner's colour.
    ctx.setTransform(this.dpr, 0, 0, this.dpr, 0, 0);
    {
      const w = this.host.nativeElement.clientWidth, h = this.host.nativeElement.clientHeight;
      const zoom = this.view.k * this.fit().u;
      for (const b of this.bases()) {
        const s = this.toScreen(b.x, b.y);
        if (s.x < -20 || s.y < -20 || s.x > w + 20 || s.y > h + 20) continue;
        const r = zoom >= 1.5 ? 7 : 5.5;
        ctx.save(); ctx.translate(s.x + 9, s.y - 8);
        ctx.beginPath(); ctx.moveTo(-r, -r); ctx.lineTo(r, -r); ctx.lineTo(r, r * 0.2); ctx.quadraticCurveTo(r * 0.6, r * 1.05, 0, r * 1.35);
        ctx.quadraticCurveTo(-r * 0.6, r * 1.05, -r, r * 0.2); ctx.closePath();
        ctx.fillStyle = b.color; ctx.fill();
        ctx.lineWidth = b.mine ? 2 : 1.2; ctx.strokeStyle = b.mine ? '#f4e7c5' : 'rgba(255,255,255,0.85)'; ctx.stroke();
        ctx.fillStyle = 'rgba(255,255,255,0.95)'; ctx.font = `700 ${r * 1.15}px system-ui, sans-serif`; ctx.textAlign = 'center';
        ctx.fillText(b.kind === 'naval' ? '\u2693' : b.kind === 'air' ? '\u2708' : '\u2605', 0, r * 0.45);
        if (zoom >= 1.5) {
          ctx.font = '600 9.5px system-ui, sans-serif'; ctx.textAlign = 'left';
          ctx.lineWidth = 2.6; ctx.strokeStyle = 'rgba(0,0,0,0.6)'; ctx.strokeText(b.label, r + 3, 3);
          ctx.fillStyle = 'rgba(255,255,255,0.9)'; ctx.fillText(b.label, r + 3, 3);
        }
        ctx.restore();
      }
    }
  }

  private visibleMarkers() { return this.view.k >= 2.5 ? this.markers() : this.markers().filter(m => m.important); }
  private unitScreen(m: MapMarker) {
    const s = this.toScreen(m.x, m.y);
    return { x: s.x + m.stack * 9 * UNIT_SCALE, y: s.y + m.stack * 7 * UNIT_SCALE };
  }

  private fillFor(ctx: CanvasRenderingContext2D, fill: string | undefined): string | CanvasPattern {
    if (!fill) return '#3a4150';
    const m = /^url\(#(.+)\)$/.exec(fill);
    if (!m) return fill;
    let pat = this.patternCache.get(m[1]);
    if (!pat) {
      const spec = this.patterns().find(p => p.id === m[1]);
      if (!spec) return '#555';
      const tile = document.createElement('canvas');
      tile.width = tile.height = 12;
      const t = tile.getContext('2d')!;
      t.fillStyle = spec.base; t.fillRect(0, 0, 12, 12);
      t.strokeStyle = spec.stripe; t.lineWidth = 3.4;
      for (let o = -12; o <= 24; o += 8) { t.beginPath(); t.moveTo(o, 12); t.lineTo(o + 12, 0); t.stroke(); }
      pat = ctx.createPattern(tile, 'repeat')!;
      pat.setTransform(new DOMMatrix().scale(0.5));
      this.patternCache.set(m[1], pat);
    }
    return pat;
  }

  /** Character positions along a label's curve, in map units (cached per label). */
  private glyphs(ctx: CanvasRenderingContext2D, l: MapLabel): Glyph[] {
    const key = `${l.id}|${l.d}|${l.size}|${l.textLength}|${l.text}`;
    const hit = this.glyphCache.get(key);
    if (hit) return hit;
    const nums = l.d.match(/-?\d+(?:\.\d+)?/g)?.map(Number) ?? [];
    const quad = l.d.includes('Q');
    const [x0, y0] = nums, [cx, cy] = quad ? [nums[2], nums[3]] : [(nums[0] + nums[2]) / 2, (nums[1] + nums[3]) / 2];
    const [x1, y1] = quad ? [nums[4], nums[5]] : [nums[2], nums[3]];
    const at = (t: number) => ({
      x: (1 - t) ** 2 * x0 + 2 * (1 - t) * t * cx + t * t * x1,
      y: (1 - t) ** 2 * y0 + 2 * (1 - t) * t * cy + t * t * y1,
    });
    // Arc-length table.
    const N = 64;
    const pts = Array.from({ length: N + 1 }, (_, i) => at(i / N));
    const cum = [0];
    for (let i = 1; i <= N; i++) cum.push(cum[i - 1] + Math.hypot(pts[i].x - pts[i - 1].x, pts[i].y - pts[i - 1].y));
    const total = cum[N];
    const pointAt = (s: number) => {
      s = Math.max(0, Math.min(total, s));
      let i = 1; while (i < N && cum[i] < s) i++;
      const f = (s - cum[i - 1]) / Math.max(1e-6, cum[i] - cum[i - 1]);
      const a = pts[i - 1], b = pts[i];
      return { x: a.x + (b.x - a.x) * f, y: a.y + (b.y - a.y) * f, ang: Math.atan2(b.y - a.y, b.x - a.x) };
    };
    ctx.font = `700 100px Georgia, 'Times New Roman', serif`;
    const chars = [...l.text];
    const widths = chars.map(ch => (ctx.measureText(ch).width * l.size) / 100);
    const spacing0 = l.size * 0.08;
    const natural = widths.reduce((a, b) => a + b, 0) + spacing0 * (chars.length - 1);
    const length = l.textLength ?? natural;
    const gap = chars.length > 1 ? (length - widths.reduce((a, b) => a + b, 0)) / (chars.length - 1) : 0;
    let s = (total - length) / 2;
    const out: Glyph[] = [];
    chars.forEach((ch, i) => {
      const p = pointAt(s + widths[i] / 2);
      out.push({ x: p.x, y: p.y, a: p.ang, ch });
      s += widths[i] + gap;
    });
    this.glyphCache.set(key, out);
    return out;
  }

  // ------------------------------------------------------------------ hit testing & input

  private provinceAt(clientX: number, clientY: number): string | null {
    const p = this.toMap(clientX, clientY);
    const ctx = this.hitCtx;
    ctx.setTransform(1, 0, 0, 1, 0, 0);
    for (const [id, g] of this.provinces) {
      const b = g.box;
      if (p.x < b[0] || p.x > b[2] || p.y < b[1] || p.y > b[3]) continue;
      if (ctx.isPointInPath(g.path, p.x, p.y)) return id;
    }
    return null;
  }

  private thingAt(clientX: number, clientY: number): { kind: 'army' | 'battle' | 'pin' | 'fleet'; id: string } | null {
    const r = this.host.nativeElement.getBoundingClientRect();
    const x = clientX - r.left, y = clientY - r.top;
    for (const h of this.deployHits) if (Math.hypot(x - h.x, y - h.y) <= h.r) return { kind: 'army', id: h.id };
    const units = this.visibleMarkers().filter(m => !m.units?.length);
    for (let i = units.length - 1; i >= 0; i--) {
      const s = this.unitScreen(units[i]);
      if (Math.abs(x - s.x) <= 12 * UNIT_SCALE && y >= s.y - 12 * UNIT_SCALE && y <= s.y + 17 * UNIT_SCALE) return { kind: 'army', id: units[i].id };
    }
    for (const f of this.ships()) { const s = this.toScreen(f.x, f.y); if (Math.hypot(x - s.x, y - s.y) <= 14) return { kind: 'fleet', id: f.id }; }
    for (const b of this.battles()) { const s = this.toScreen(b.x, b.y); if (Math.hypot(x - s.x, y - s.y) <= 11) return { kind: 'battle', id: b.id }; }
    for (const p of this.pins()) { const s = this.toScreen(p.x, p.y); if (Math.hypot(x - s.x, y - s.y) <= 9) return { kind: 'pin', id: p.id }; }
    return null;
  }

  private onWheel(e: WheelEvent) {
    e.preventDefault();
    const p = this.toView(e.clientX, e.clientY);
    this.zoomAt(e.deltaY < 0 ? 1.3 : 1 / 1.3, p.x, p.y);
  }

  private onDown(e: PointerEvent) {
    if ((e.target as Element).closest?.('.zoom')) return;
    cancelAnimationFrame(this.frame); this.frame = 0;
    this.target = { ...this.view };
    const p = this.toView(e.clientX, e.clientY);
    this.drag = { x: p.x, y: p.y, tx: this.view.tx, ty: this.view.ty, moved: false, id: e.pointerId };
  }

  private hoverPending = false;
  private onMove(e: PointerEvent) {
    if (!this.drag) {
      if (this.hoverPending) return;
      this.hoverPending = true;
      requestAnimationFrame(() => {
        this.hoverPending = false;
        const id = this.provinceAt(e.clientX, e.clientY);
        if (id !== this.hovered) { this.hovered = id; this.request(); this.zone.run(() => this.hover.emit(id)); }
      });
      return;
    }
    const p = this.toView(e.clientX, e.clientY);
    const dx = p.x - this.drag.x, dy = p.y - this.drag.y;
    const { u } = this.fit();
    if (!this.drag.moved && Math.hypot(dx, dy) * u > 4) {
      this.drag.moved = true;
      this.moving = true;
      this.host.nativeElement.setPointerCapture(this.drag.id);
    }
    if (this.drag.moved) {
      this.view.tx = this.drag.tx + dx; this.view.ty = this.drag.ty + dy;
      this.target = { ...this.view };
      this.request();
    }
  }

  private onUp(e: PointerEvent) {
    const d = this.drag;
    this.drag = null;
    if (!d) return;
    if (d.moved) { this.host.nativeElement.releasePointerCapture(d.id); this.settle(40); return; }
    if ((e.target as Element).closest?.('.zoom')) return;
    const thing = this.thingAt(e.clientX, e.clientY);
    const province = thing ? null : this.provinceAt(e.clientX, e.clientY);
    this.zone.run(() => {
      if (thing?.kind === 'army') this.markerClick.emit(thing.id);
      else if (thing?.kind === 'battle') this.battleClick.emit(thing.id);
      else if (thing?.kind === 'fleet') this.fleetClick.emit(thing.id);
      else if (thing?.kind === 'pin') this.pinClick.emit(thing.id);
      else if (province) this.provinceClick.emit(province);
    });
  }
}

// ---------------------------------------------------------------------- helpers

function bbox(d: string): [number, number, number, number] {
  const nums = d.match(/-?\d+(?:\.\d+)?/g)?.map(Number) ?? [];
  let x0 = Infinity, y0 = Infinity, x1 = -Infinity, y1 = -Infinity;
  for (let i = 0; i + 1 < nums.length; i += 2) {
    x0 = Math.min(x0, nums[i]); x1 = Math.max(x1, nums[i]); y0 = Math.min(y0, nums[i + 1]); y1 = Math.max(y1, nums[i + 1]);
  }
  return [x0, y0, x1, y1];
}

function star(ctx: CanvasRenderingContext2D, outer: number, inner: number) {
  for (let i = 0; i < 10; i++) {
    const r = i % 2 ? inner : outer, a = (Math.PI / 5) * i - Math.PI / 2;
    i ? ctx.lineTo(Math.cos(a) * r, Math.sin(a) * r) : ctx.moveTo(Math.cos(a) * r, Math.sin(a) * r);
  }
  ctx.closePath();
}

/** NATO-style unit symbol: blue rectangle friendly, red diamond hostile, green square neutral. */
function drawUnit(ctx: CanvasRenderingContext2D, x: number, y: number, scale: number, m: MapMarker) {
  ctx.save();
  ctx.translate(x, y);
  ctx.scale(scale, scale);
  ctx.lineJoin = 'miter';
  const hostile = m.affiliation === 'hostile';
  ctx.beginPath();
  if (m.affiliation === 'friend') ctx.rect(-8, -5.5, 16, 11);
  else if (hostile) { ctx.moveTo(0, -8); ctx.lineTo(8, 0); ctx.lineTo(0, 8); ctx.lineTo(-8, 0); ctx.closePath(); }
  else ctx.rect(-6.5, -6.5, 13, 13);
  ctx.fillStyle = AFFIL_FILL[m.affiliation];
  ctx.fill();
  ctx.strokeStyle = m.selected ? '#ffd34d' : m.mine ? '#fff7d6' : '#111';
  ctx.lineWidth = m.selected ? 2.2 : m.mine ? 1.3 : 1;
  ctx.stroke();
  // Infantry cross.
  ctx.beginPath();
  if (m.affiliation === 'friend') { ctx.moveTo(-8, -5.5); ctx.lineTo(8, 5.5); ctx.moveTo(-8, 5.5); ctx.lineTo(8, -5.5); }
  else if (hostile) { ctx.moveTo(-4, -4); ctx.lineTo(4, 4); ctx.moveTo(-4, 4); ctx.lineTo(4, -4); }
  else { ctx.moveTo(-6.5, -6.5); ctx.lineTo(6.5, 6.5); ctx.moveTo(-6.5, 6.5); ctx.lineTo(6.5, -6.5); }
  ctx.strokeStyle = '#111'; ctx.lineWidth = 0.9; ctx.stroke();
  if (m.mechanized) { ctx.beginPath(); ctx.ellipse(0, 0, 4.4, 2.4, 0, 0, Math.PI * 2); ctx.stroke(); }
  // Owner colour bar.
  const by = hostile ? 9 : 7;
  ctx.fillStyle = m.color; ctx.fillRect(-8, by, 16, 2.2);
  ctx.lineWidth = 0.4; ctx.strokeRect(-8, by, 16, 2.2);
  // Echelon and strength.
  ctx.textAlign = 'center';
  ctx.lineJoin = 'round';
  ctx.strokeStyle = 'rgba(0,0,0,0.65)';
  ctx.fillStyle = '#fff';
  ctx.font = '700 5px system-ui, sans-serif';
  ctx.lineWidth = 1.4;
  const ey = hostile ? -9.5 : -7.5;
  ctx.strokeText(m.echelon, 0, ey); ctx.fillText(m.echelon, 0, ey);
  ctx.font = '600 6.2px system-ui, sans-serif';
  ctx.lineWidth = 1.7;
  const sy = hostile ? 17.5 : 15.5;
  ctx.strokeText(m.label, 0, sy); ctx.fillText(m.label, 0, sy);
  ctx.restore();
}

/** A soft, paper-like grain drawn once into a canvas and tiled over the land. */
function makeTexture(): HTMLCanvasElement | null {
  if (typeof document === 'undefined') return null;
  const c = document.createElement('canvas');
  c.width = c.height = 320;
  const ctx = c.getContext('2d');
  if (!ctx) return null;
  let seed = 7;
  const rnd = () => ((seed = (seed * 16807) % 2147483647) / 2147483647);
  for (let i = 0; i < 900; i++) {
    const x = rnd() * 320, y = rnd() * 320, r = 2 + rnd() * 18;
    const dark = rnd() < 0.55;
    const g = ctx.createRadialGradient(x, y, 0, x, y, r);
    g.addColorStop(0, dark ? 'rgba(0,0,0,0.10)' : 'rgba(255,255,255,0.07)');
    g.addColorStop(1, 'rgba(0,0,0,0)');
    ctx.fillStyle = g;
    for (const ox of [-320, 0, 320]) for (const oy of [-320, 0, 320]) { ctx.save(); ctx.translate(ox, oy); ctx.fillRect(x - r, y - r, r * 2, r * 2); ctx.restore(); }
  }
  for (let i = 0; i < 5000; i++) {
    ctx.fillStyle = rnd() < 0.5 ? 'rgba(0,0,0,0.06)' : 'rgba(255,255,255,0.05)';
    ctx.fillRect(rnd() * 320, rnd() * 320, 1, 1);
  }
  return c;
}
