import { ChangeDetectionStrategy, Component, computed, effect, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { DecimalPipe } from '@angular/common';
import { GameStore, fmtMoney } from '../game.store';
import { ApiService, errorText } from '../api.service';
import { AircraftDesign } from '../models';
import { AircraftSilhouetteComponent } from '../shared/aircraft-silhouette.component';

const STATS: { key: keyof AircraftDesign; label: string; max: number }[] = [
  { key: 'air', label: 'Air-to-air', max: 18 }, { key: 'ground', label: 'Ground attack', max: 22 }, { key: 'survival', label: 'Survivability', max: 12 },
  { key: 'stealth', label: 'Stealth', max: 10 }, { key: 'sensors', label: 'Sensors', max: 8 }, { key: 'range', label: 'Range (km)', max: 6000 },
];

/** Design an aircraft: an airframe and its weapons and systems. */
@Component({
  selector: 'wl-aircraft-designer',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, DecimalPipe, AircraftSilhouetteComponent],
  template: `
    <div class="backdrop" (click)="close()"></div>
    <section class="designer" role="dialog" aria-label="Aircraft designer">
      <header><h2>Aircraft designer</h2><button type="button" class="x" (click)="close()">\u2715</button></header>
      @if (store.catalogue(); as cat) {
        <div class="frames">
          @for (f of cat.frames; track f.id) {
            <button type="button" [class.sel]="frame() === f.id" (click)="pickFrame(f.id)"><span>{{ f.name }}</span><em>{{ f.slots }} hardpoints \u00b7 base {{ f.base }}</em></button>
          }
        </div>
        <div class="body">
          <div class="left">
            <div class="pic"><wl-aircraft [frame]="frame()" [modules]="modules()" /></div>
            <label class="name">Aircraft name <input [(ngModel)]="name" placeholder="e.g. Harrier II" maxlength="40" /></label>
            <h3>Hardpoints ({{ modules().length }}/{{ slots() }})</h3>
            <div class="slots">
              @for (m of modules(); track $index; let i = $index) { <button type="button" class="slot full" (click)="remove(i)">{{ systemName(m) }} <b>\u2715</b></button> }
              @for (e of empty(); track $index) { <span class="slot">empty</span> }
            </div>
            <h3>Weapons and systems</h3>
            <div class="mods">
              @for (m of allowed(); track m.id) {
                <button type="button" (click)="add(m.id)" [disabled]="modules().length >= slots()" [title]="m.help"><strong>{{ m.name }}</strong><em>{{ money(m.cost) }}</em><small>{{ m.help }}</small></button>
              }
            </div>
          </div>
          <div class="right">
            @if (preview(); as d) {
              <div class="cost">
                <div><span>Per squadron</span><b>{{ money(d.cost) }}</b></div>
                <div><span>Aircraft</span><b>{{ d.size }}</b></div>
                <div><span>Build time</span><b>{{ d.months }} mo</b></div>
                <div><span>Airbase</span><b>level {{ d.base }}</b></div>
              </div>
              @for (s of stats; track s.key) {
                <div class="stat"><span>{{ s.label }}</span><div class="bar"><i [style.width.%]="pct(d, s)"></i></div><b>{{ $any(d[s.key]) | number: '1.0-1' }}</b></div>
              }
            }
            @if (error()) { <p class="err">{{ error() }}</p> }
            <button type="button" class="save" (click)="save()" [disabled]="!preview() || !name.trim() || store.busy()">Save aircraft</button>
            <p class="muted">Saved types appear in the Air force order list.</p>
          </div>
        </div>
      }
    </section>
  `,
  styles: `
    .backdrop { position: fixed; inset: 0; background: rgba(4,8,16,0.6); z-index: 40; }
    .designer { position: fixed; left: 50%; top: 50%; transform: translate(-50%, -50%); width: min(960px, 94vw); max-height: 90vh; overflow-y: auto; background: #0f1727;
      border: 1px solid #2a3a5a; border-radius: 14px; z-index: 41; padding: 14px 18px; box-shadow: 0 20px 60px rgba(0,0,0,0.6); }
    header { display: flex; align-items: center; } h2 { margin: 0; font-family: Georgia, serif; font-weight: 400; }
    .x { margin-left: auto; background: none !important; border: none !important; color: #9aa6bd !important; font-size: 16px; cursor: pointer; }
    h3 { font-size: 11px; text-transform: uppercase; letter-spacing: 0.12em; color: #9aa6bd; margin: 12px 0 6px; }
    .frames { display: flex; flex-wrap: wrap; gap: 6px; margin: 10px 0; }
    .frames button { display: flex; flex-direction: column; align-items: flex-start; padding: 6px 10px !important; font-size: 12.5px; }
    .frames em { font-size: 10px; color: #8994a9; font-style: normal; } .frames .sel { border-color: #d9b45b !important; background: #2a2412 !important; }
    .body { display: grid; grid-template-columns: 1.4fr 1fr; gap: 18px; }
    .pic { background: radial-gradient(#1c2d4a, #0d1a2c); border-radius: 10px; padding: 8px 60px; }
    .name { display: flex; flex-direction: column; gap: 4px; font-size: 12px; color: #9aa6bd; margin-top: 10px; }
    .slots { display: flex; flex-wrap: wrap; gap: 5px; }
    .slot { font-size: 11.5px; padding: 4px 9px; border-radius: 6px; border: 1px dashed #3a4a6a; color: #6f7a90; }
    .slot.full { border-style: solid; border-color: #4a6a9a; color: #e0e1dd; background: #1b2944; cursor: pointer; } .slot b { color: #ef8a7a; margin-left: 4px; }
    .mods { display: grid; grid-template-columns: repeat(auto-fill, minmax(170px, 1fr)); gap: 5px; }
    .mods button { display: grid; grid-template-columns: 1fr auto; text-align: left; padding: 6px 8px !important; gap: 0 6px; }
    .mods strong { font-size: 12px; } .mods em { font-size: 11px; color: #e6c779; font-style: normal; } .mods small { grid-column: 1 / 3; font-size: 10.5px; color: #8994a9; }
    .cost { display: grid; grid-template-columns: 1fr 1fr; gap: 5px; margin-bottom: 10px; }
    .cost div { background: #16213a; border-radius: 8px; padding: 5px 8px; display: flex; flex-direction: column; }
    .cost span { font-size: 10px; color: #7d889e; text-transform: uppercase; } .cost b { font-size: 14px; }
    .stat { display: grid; grid-template-columns: 110px 1fr 46px; align-items: center; gap: 6px; font-size: 12px; margin: 3px 0; }
    .stat span { color: #b8c0d0; } .stat b { text-align: right; font-variant-numeric: tabular-nums; }
    .bar { height: 6px; background: #1d2a44; border-radius: 3px; overflow: hidden; } .bar i { display: block; height: 100%; background: #338ced; }
    .save { width: 100%; margin-top: 12px; background: #d9b45b !important; color: #12100b !important; border: none !important; font-weight: 700; }
    .err { color: #ff9a8a; font-size: 12px; } .muted { color: #8994a9; font-size: 11.5px; }
    @media (max-width: 800px) { .body { grid-template-columns: 1fr; } }
  `,
})
export class AircraftDesignerComponent {
  readonly store = inject(GameStore);
  private readonly api = inject(ApiService);
  readonly money = fmtMoney;
  readonly stats = STATS;
  readonly frame = signal('multirole');
  readonly modules = signal<string[]>(['aam_long', 'guided_bombs', 'radar']);
  readonly preview = signal<AircraftDesign | null>(null);
  readonly error = signal<string | null>(null);
  name = '';

  readonly slots = computed(() => this.store.catalogue()?.frames.find(f => f.id === this.frame())?.slots ?? 0);
  readonly empty = computed(() => Array.from({ length: Math.max(0, this.slots() - this.modules().length) }));
  readonly allowed = computed(() => {
    const f = this.store.catalogue()?.frames.find(x => x.id === this.frame());
    return (this.store.catalogue()?.systems ?? []).filter(m => f?.allowed.includes(m.id));
  });

  constructor() {
    void this.store.loadCatalogue();
    effect(() => {
      const hull = this.frame(), modules = this.modules(), g = this.store.game();
      if (!g) return;
      this.api.previewAircraft(g.id, { name: 'preview', hull, modules })
        .then(d => { this.preview.set(d); this.error.set(null); })
        .catch(e => { this.preview.set(null); this.error.set(errorText(e)); });
    });
  }

  systemName(id: string) { return this.store.catalogue()?.systems.find(m => m.id === id)?.name ?? id; }
  pickFrame(id: string) {
    this.frame.set(id);
    const f = this.store.catalogue()?.frames.find(x => x.id === id);
    this.modules.set(this.modules().filter(m => f?.allowed.includes(m)).slice(0, f?.slots ?? 0));
  }
  add(id: string) { if (this.modules().length < this.slots()) this.modules.set([...this.modules(), id]); }
  remove(i: number) { this.modules.set(this.modules().filter((_, j) => j !== i)); }
  pct(d: AircraftDesign, s: { key: keyof AircraftDesign; max: number }) { return Math.min(100, ((d[s.key] as number) / s.max) * 100); }
  async save() { if (await this.store.saveAircraft({ name: this.name.trim(), hull: this.frame(), modules: this.modules() })) this.close(); }
  close() { this.store.aircraftDesignerOpen.set(false); }
}
