import { ChangeDetectionStrategy, Component, computed, effect, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { DecimalPipe } from '@angular/common';
import { GameStore, fmtMoney } from '../game.store';
import { ApiService, errorText } from '../api.service';
import { ShipDesign } from '../models';
import { ShipSilhouetteComponent } from '../shared/ship-silhouette.component';

const STATS: { key: keyof ShipDesign; label: string; max: number }[] = [
  { key: 'attack', label: 'Anti-ship', max: 20 }, { key: 'air', label: 'Air power', max: 50 }, { key: 'antiAir', label: 'Air defence', max: 20 },
  { key: 'antiSub', label: 'Anti-submarine', max: 14 }, { key: 'landAttack', label: 'Land attack', max: 14 }, { key: 'defense', label: 'Toughness', max: 40 },
  { key: 'speed', label: 'Speed', max: 6 }, { key: 'stealth', label: 'Stealth', max: 12 }, { key: 'transport', label: 'Troop lift (k)', max: 10 },
];

/** Design a ship class: pick a hull, fill its slots with modules, name it and save. */
@Component({
  selector: 'wl-ship-designer',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, DecimalPipe, ShipSilhouetteComponent],
  template: `
    <div class="backdrop" (click)="close()"></div>
    <section class="designer" role="dialog" aria-label="Ship designer">
      <header>
        <h2>Ship designer</h2>
        <button type="button" class="x" (click)="close()">\u2715</button>
      </header>
      @if (store.catalogue(); as cat) {
        <div class="hulls">
          @for (h of cat.hulls; track h.id) {
            <button type="button" [class.sel]="hull() === h.id" (click)="pickHull(h.id)">
              <span>{{ h.name }}</span><em>{{ h.slots }} slots \u00b7 yard {{ h.yard }}</em>
            </button>
          }
        </div>
        <div class="body">
          <div class="left">
            <div class="ship"><wl-ship [hull]="hull()" [modules]="modules()" /></div>
            <label class="name">Class name <input [(ngModel)]="name" placeholder="e.g. Vigilant-class" maxlength="40" /></label>
            <h3>Slots ({{ modules().length }}/{{ slots() }})</h3>
            <div class="slots">
              @for (m of modules(); track $index; let i = $index) {
                <button type="button" class="slot full" (click)="remove(i)" title="Remove">{{ moduleName(m) }} <b>\u2715</b></button>
              }
              @for (e of empty(); track $index) { <span class="slot">empty</span> }
            </div>
            <h3>Modules</h3>
            <div class="mods">
              @for (m of allowed(); track m.id) {
                <button type="button" (click)="add(m.id)" [disabled]="modules().length >= slots()" [title]="m.help">
                  <strong>{{ m.name }}</strong><em>{{ money(m.cost) }}</em><small>{{ m.help }}</small>
                </button>
              }
            </div>
          </div>
          <div class="right">
            @if (preview(); as d) {
              <div class="cost">
                <div><span>Cost per hull</span><b>{{ money(d.cost) }}</b></div>
                <div><span>Build time</span><b>{{ d.months }} months</b></div>
                <div><span>Shipyard</span><b>level {{ d.yard }}</b></div>
                <div><span>Upkeep</span><b>{{ money(d.cost * 0.004) }}/mo</b></div>
              </div>
              @for (s of stats; track s.key) {
                <div class="stat"><span>{{ s.label }}</span><div class="bar"><i [style.width.%]="pct(d, s)"></i></div><b>{{ $any(d[s.key]) | number: '1.0-1' }}</b></div>
              }
            }
            @if (error()) { <p class="err">{{ error() }}</p> }
            <button type="button" class="save" (click)="save()" [disabled]="!preview() || !name.trim() || store.busy()">Save class</button>
            <p class="muted">Saved classes appear in the Navy tab's build list. Bigger hulls need bigger shipyards.</p>
          </div>
        </div>
      } @else { <p class="muted">Loading catalogue\u2026</p> }
    </section>
  `,
  styles: `
    .backdrop { position: fixed; inset: 0; background: rgba(4,8,16,0.6); z-index: 40; }
    .designer { position: fixed; left: 50%; top: 50%; transform: translate(-50%, -50%); width: min(980px, 94vw); max-height: 90vh; overflow-y: auto;
      background: #0f1727; border: 1px solid #333c4b; border-radius: 14px; z-index: 41; padding: 14px 18px; box-shadow: 0 20px 60px rgba(0,0,0,0.6); }
    header { display: flex; align-items: center; } h2 { margin: 0; font-family: Georgia, serif; font-weight: 400; }
    .x { margin-left: auto; background: none !important; border: none !important; color: #a89f8a !important; font-size: 16px; cursor: pointer; }
    h3 { font-size: 11px; text-transform: uppercase; letter-spacing: 0.12em; color: #a89f8a; margin: 12px 0 6px; }
    .hulls { display: flex; flex-wrap: wrap; gap: 6px; margin: 10px 0; }
    .hulls button { display: flex; flex-direction: column; align-items: flex-start; padding: 6px 10px !important; font-size: 12.5px; }
    .hulls button em { font-size: 10px; color: #968e7b; font-style: normal; } .hulls .sel { border-color: #c9a35b !important; background: #2a2412 !important; }
    .body { display: grid; grid-template-columns: 1.4fr 1fr; gap: 18px; }
    .ship { background: linear-gradient(#16233a, #0d1a2c); border-radius: 10px; padding: 8px; }
    .name { display: flex; flex-direction: column; gap: 4px; font-size: 12px; color: #a89f8a; margin-top: 10px; }
    .slots { display: flex; flex-wrap: wrap; gap: 5px; }
    .slot { font-size: 11.5px; padding: 4px 9px; border-radius: 6px; border: 1px dashed #3a4a6a; color: #766f5f; }
    .slot.full { border-style: solid; border-color: #4a6a9a; color: #ece3cf; background: #1b2944; cursor: pointer; } .slot b { color: #ef8a7a; margin-left: 4px; }
    .mods { display: grid; grid-template-columns: repeat(auto-fill, minmax(170px, 1fr)); gap: 5px; }
    .mods button { display: grid; grid-template-columns: 1fr auto; text-align: left; padding: 6px 8px !important; gap: 0 6px; }
    .mods strong { font-size: 12px; } .mods em { font-size: 11px; color: #e6c779; font-style: normal; } .mods small { grid-column: 1 / 3; font-size: 10.5px; color: #968e7b; }
    .cost { display: grid; grid-template-columns: 1fr 1fr; gap: 5px; margin-bottom: 10px; }
    .cost div { background: #151d2a; border-radius: 8px; padding: 5px 8px; display: flex; flex-direction: column; }
    .cost span { font-size: 10px; color: #847c6a; text-transform: uppercase; letter-spacing: 0.05em; } .cost b { font-size: 14px; }
    .stat { display: grid; grid-template-columns: 110px 1fr 40px; align-items: center; gap: 6px; font-size: 12px; margin: 3px 0; }
    .stat span { color: #c4baa4; } .stat b { text-align: right; font-variant-numeric: tabular-nums; }
    .bar { height: 6px; background: #1c2533; border-radius: 3px; overflow: hidden; } .bar i { display: block; height: 100%; background: #338ced; border-radius: 3px; }
    .save { width: 100%; margin-top: 12px; background: #c9a35b !important; color: #12100b !important; border: none !important; font-weight: 700; }
    .err { color: #ff9a8a; font-size: 12px; } .muted { color: #968e7b; font-size: 11.5px; }
    @media (max-width: 800px) { .body { grid-template-columns: 1fr; } }
  `,
})
export class ShipDesignerComponent {
  readonly store = inject(GameStore);
  private readonly api = inject(ApiService);
  readonly money = fmtMoney;
  readonly stats = STATS;
  readonly hull = signal('destroyer');
  readonly modules = signal<string[]>(['anti_ship_missiles', 'sam', 'radar']);
  readonly preview = signal<ShipDesign | null>(null);
  readonly error = signal<string | null>(null);
  name = '';

  readonly slots = computed(() => this.store.catalogue()?.hulls.find(h => h.id === this.hull())?.slots ?? 0);
  readonly empty = computed(() => Array.from({ length: Math.max(0, this.slots() - this.modules().length) }));
  readonly allowed = computed(() => {
    const h = this.store.catalogue()?.hulls.find(x => x.id === this.hull());
    return (this.store.catalogue()?.modules ?? []).filter(m => h?.allowed.includes(m.id));
  });

  constructor() {
    void this.store.loadCatalogue();
    // Ask the server for exact statistics whenever the design changes.
    effect(() => {
      const hull = this.hull(), modules = this.modules(), g = this.store.game();
      if (!g) return;
      this.api.previewDesign(g.id, { name: 'preview', hull, modules })
        .then(d => { this.preview.set(d); this.error.set(null); })
        .catch(e => { this.preview.set(null); this.error.set(errorText(e)); });
    });
  }

  moduleName(id: string) { return this.store.catalogue()?.modules.find(m => m.id === id)?.name ?? id; }
  pickHull(id: string) {
    this.hull.set(id);
    const h = this.store.catalogue()?.hulls.find(x => x.id === id);
    const keep = this.modules().filter(m => h?.allowed.includes(m)).slice(0, h?.slots ?? 0);
    this.modules.set(id === 'carrier' && !keep.includes('air_wing') ? ['air_wing', ...keep].slice(0, h?.slots ?? 0) : keep);
  }
  add(id: string) { if (this.modules().length < this.slots()) this.modules.set([...this.modules(), id]); }
  remove(i: number) { this.modules.set(this.modules().filter((_, j) => j !== i)); }
  pct(d: ShipDesign, s: { key: keyof ShipDesign; max: number }) { return Math.min(100, ((d[s.key] as number) / s.max) * 100); }
  async save() {
    if (await this.store.saveDesign({ name: this.name.trim(), hull: this.hull(), modules: this.modules() })) this.close();
  }
  close() { this.store.designerOpen.set(false); }
}
