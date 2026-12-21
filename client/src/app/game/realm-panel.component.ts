import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { GameStore, fmtMoney } from '../game.store';
import { Region } from '../models';

/** The 1400s: the crown, the estates, vassals, faith, and the world beyond the known coasts. */
@Component({
  selector: 'wl-realm-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DecimalPipe, FormsModule],
  template: `
    @if (store.game(); as g) {
      @if (store.player(); as n) {
        @if (n.realm; as r) {
          <h3>The crown</h3>
          <div class="people">
            <div><span>Ruler</span><strong>{{ ruler()?.name ?? 'none' }}</strong><em>{{ ruler() ? ruler()!.title + ', ' + ruler()!.age : '' }}</em></div>
            <div><span>Heir</span><strong [class.neg]="!heir()">{{ heir()?.name ?? 'No heir!' }}</strong><em>{{ heir() ? 'aged ' + heir()!.age : 'the succession is in danger' }}</em></div>
          </div>
          <p class="muted small">House {{ r.dynasty || 'unknown' }} · {{ words(r.religion) }} · {{ words(r.culture) }}
            @if (r.regency > 0) { · <span class="warn">regency, {{ r.regency }} months left</span> }
            @if (r.excommunicated) { · <span class="warn">excommunicated</span> }
            @if (r.claimant) { · <span class="warn">throne claimed by {{ store.nationName(r.claimant) }}</span> }</p>
          <div class="bar"><label>Legitimacy <b>{{ r.legitimacy | number: '1.0-0' }}</b></label><div><i [style.width.%]="r.legitimacy" [style.background]="color(r.legitimacy)"></i></div></div>
          <div class="bar"><label>Crown authority <b>{{ r.authority | number: '1.0-0' }}</b></label><div><i [style.width.%]="r.authority" style="background:#b78b4a"></i></div></div>
          <div class="bar"><label>Prestige <b>{{ r.prestige | number: '1.0-0' }}</b></label><div><i [style.width.%]="50 + r.prestige / 2" style="background:#7d6bc7"></i></div></div>
          <div class="btns">
            <button type="button" (click)="heirPrompt()">Name an heir</button>
            @if (!r.leviesRaised) { <button type="button" (click)="cmd({ type: 'raise_levies' })" title="Manpower and armies surge; the harvest and treasury suffer">Raise the levies</button> }
            @else { <button type="button" (click)="cmd({ type: 'dismiss_levies' })">Send levies home ({{ g.turn - r.leviesSince }} mo)</button> }
          </div>

          <h3>The estates</h3>
          @for (e of estates(); track e.id) {
            <div class="estate">
              <div class="bar"><label>{{ estateName(e.id) }} <b>loyalty {{ e.loyalty | number: '1.0-0' }}</b> · influence {{ e.influence | number: '1.0-0' }}</label>
                <div><i [style.width.%]="e.loyalty" [style.background]="color(e.loyalty)"></i></div></div>
              @if (e.privileges.length) { <p class="muted small">Privileges: {{ e.privileges.join(', ') }}</p> }
              <div class="btns small-btns">
                <button type="button" (click)="privilege(e.id, true)" title="Loyalty rises, crown authority falls">Grant privilege</button>
                @if (e.privileges.length) { <button type="button" (click)="privilege(e.id, false)" title="Authority rises; they will be furious">Revoke</button> }
              </div>
            </div>
          }
          <p class="muted small">Below 30 an estate obstructs the crown; below 15 it rises in revolt.</p>

          @if (r.liege) {
            <h3>Liege</h3>
            <p>{{ store.nationName(r.liege) }} <span class="muted">({{ r.bond }}, fealty {{ r.fealty | number: '1.0-0' }})</span></p>
          }
          @if (vassals().length) {
            <h3>Vassals</h3>
            @for (v of vassals(); track v.code) {
              <div class="row" (click)="store.selectNation(v.code); store.tab.set('diplomacy')">
                <span class="swatch" [style.background]="v.color"></span>{{ v.name }}
                <span class="muted small">{{ v.realm?.bond }}</span>
                <b [class.neg]="(v.realm?.fealty ?? 0) < 30">fealty {{ v.realm?.fealty | number: '1.0-0' }}</b>
              </div>
            }
          }

          <h3>Faith</h3>
          <p class="muted small">
            @if (g.church?.papacy) { The Pope sits in {{ store.nationName(g.church!.papacy) }}. }
            @if (g.church?.antipope) { A rival pope, backed by {{ store.nationName(g.church!.antipope) }}, divides Christendom. }
            @if (g.church?.emperor) { The Holy Roman Emperor is the ruler of {{ store.nationName(g.church!.emperor) }}. }
            @if (g.church?.crusade; as c) { A {{ c.kind }} is under way against {{ store.nationName(c.target) }}. }
          </p>
          @if (otherFaith().length) {
            <p class="muted small">Provinces of other faiths: {{ otherFaith().length }}. Missionaries can be sent from the Province tab.</p>
          }

          <h3>The known world</h3>
          <p class="muted small">{{ r.known.length }} of {{ regions().length }} regions known · {{ r.colonists | number: '1.1-1' }}k colonists ready</p>
          <div class="regions">
            @for (x of regions(); track x.id) {
              <span class="reg" [class.known]="r.known.includes(x.id)" [class.new]="x.world !== 'old'" [title]="x.name">{{ x.name }}</span>
            }
          </div>
          <h4>Send an expedition</h4>
          <div class="inline">
            <select [ngModel]="target()" (ngModelChange)="target.set($event)">
              <option value="">Choose a region…</option>
              @for (x of unknown(); track x.id) { <option [value]="x.id">{{ x.name }}</option> }
            </select>
            <input type="number" min="0.05" max="2" step="0.05" [ngModel]="funding()" (ngModelChange)="funding.set($event)" title="Funding, millions of ducats" />
            <button type="button" [disabled]="!target()" (click)="explore()">Sail</button>
          </div>
          <p class="muted small">Funding {{ money(funding()) }}. Open-ocean voyages need caravels and navigation advances; many never return.</p>
          @for (e of expeditions(); track e.id) {
            <div class="exp" [class.lost]="e.status === 'lost'">
              <strong>{{ regionName(e.target) }}</strong>
              <span>{{ e.status === 'sailing' ? (e.bySea ? e.ships + ' ships, ' : 'overland, ') + e.months + ' months out' : e.status }}</span>
              @if (e.result) { <p class="small">{{ e.result }}</p> }
            </div>
          }

          @if (colonies().length) {
            <h3>Colonies</h3>
            @for (c of colonies(); track c.province) {
              <div class="proj" (click)="store.selectProvince(c.province)">
                <span>{{ c.name }} <em>{{ c.settlers | number: '1.1-1' }}k settlers</em></span>
                <div class="meter"><i [style.width.%]="c.progress"></i></div>
                <b>{{ c.progress | number: '1.0-0' }}%</b>
              </div>
            }
          }
          @if (g.church?.discoveries?.length) {
            <h3>Discoveries</h3>
            @for (d of g.church!.discoveries.slice(-6).reverse(); track d.id) {
              <p class="small"><b>{{ d.name }}</b> <span class="muted">by {{ store.nationName(d.by) }}, {{ d.date }}</span></p>
            }
          }
        }
      }
    }
  `,
  styles: `
    h3 { font-size: 12px; text-transform: uppercase; letter-spacing: 0.1em; color: #9aa6bd; margin: 18px 0 8px; }
    h4 { font-size: 12px; color: #c8cfdc; margin: 10px 0 6px; font-weight: 600; }
    .muted { color: #9aa6bd; } .small { font-size: 12px; } p { margin: 4px 0; }
    .warn { color: #e0a45a; } .neg { color: #ff8a8a; }
    .people { display: grid; grid-template-columns: 1fr 1fr; gap: 8px; }
    .people div { background: #16213a; border: 1px solid #26344f; border-radius: 8px; padding: 8px 10px; display: flex; flex-direction: column; gap: 2px; }
    .people span { font-size: 11px; color: #9aa6bd; text-transform: uppercase; letter-spacing: 0.08em; }
    .people strong { font-family: Georgia, serif; font-size: 15px; }
    .people em { font-size: 12px; color: #9aa6bd; font-style: normal; }
    .bar { margin: 6px 0; } .bar label { font-size: 12px; color: #c8cfdc; display: block; margin-bottom: 3px; }
    .bar > div { height: 6px; background: #1b263b; border-radius: 3px; overflow: hidden; } .bar i { display: block; height: 100%; }
    .btns { display: flex; flex-wrap: wrap; gap: 6px; margin: 8px 0; }
    .small-btns button { font-size: 11px; padding: 3px 8px; }
    .estate { margin-bottom: 6px; }
    .row { display: flex; gap: 8px; align-items: center; padding: 4px 0; cursor: pointer; font-size: 13px; }
    .row b { margin-left: auto; font-weight: 500; font-size: 12px; }
    .swatch { width: 10px; height: 10px; border-radius: 2px; display: inline-block; }
    .regions { display: flex; flex-wrap: wrap; gap: 4px; }
    .reg { font-size: 11px; padding: 2px 6px; border-radius: 4px; background: #121a2a; color: #556079; border: 1px dashed #2a3650; }
    .reg.known { background: #1d2a44; color: #c8cfdc; border: 1px solid #34486d; }
    .reg.known.new { background: #2c2414; border-color: #8a6d35; color: #f0d79c; }
    .inline { display: flex; gap: 6px; align-items: center; } .inline select { flex: 1; min-width: 0; } .inline input { width: 70px; }
    .exp { background: #16213a; border: 1px solid #26344f; border-radius: 8px; padding: 6px 10px; margin: 6px 0; font-size: 13px; display: flex; flex-wrap: wrap; gap: 6px; }
    .exp span { color: #9aa6bd; font-size: 12px; margin-left: auto; } .exp p { flex-basis: 100%; color: #c8cfdc; }
    .exp.lost { border-color: #6b2c31; }
    .proj { display: grid; grid-template-columns: 1fr 80px 40px; gap: 8px; align-items: center; font-size: 13px; cursor: pointer; margin: 4px 0; }
    .proj em { color: #9aa6bd; font-style: normal; font-size: 12px; }
    .meter { height: 6px; background: #1b263b; border-radius: 3px; overflow: hidden; } .meter i { display: block; height: 100%; background: #c9a45c; }
  `,
})
export class RealmPanelComponent {
  readonly store = inject(GameStore);
  readonly target = signal('');
  readonly funding = signal(0.3);
  readonly money = fmtMoney;

  readonly ruler = computed(() => this.holder('head_of_state'));
  readonly heir = computed(() => this.holder('heir'));
  readonly estates = computed(() => Object.values(this.store.player()?.realm?.estates ?? {}));
  readonly vassals = computed(() => {
    const g = this.store.game();
    return g ? Object.values(g.nations).filter(n => n.alive && n.realm?.liege === g.playerNation) : [];
  });
  readonly regions = computed<Region[]>(() => this.store.catalogue()?.regions ?? []);
  readonly unknown = computed(() => {
    const known = new Set(this.store.player()?.realm?.known ?? []);
    return this.regions().filter(r => !known.has(r.id) && r.neighbors.some(x => known.has(x)) || !known.has(r.id) && r.world !== 'old');
  });
  readonly expeditions = computed(() => {
    const g = this.store.game();
    return g ? (g.expeditions ?? []).filter(e => e.owner === g.playerNation).slice(-5).reverse() : [];
  });
  readonly colonies = computed(() => {
    const g = this.store.game();
    return g ? (g.colonies ?? []).filter(c => c.owner === g.playerNation) : [];
  });
  readonly otherFaith = computed(() => {
    const g = this.store.game(), r = this.store.player()?.realm;
    return g && r ? Object.values(g.provinces).filter(p => p.owner === g.playerNation && p.religion && p.religion !== r.religion) : [];
  });

  private holder(role: string) {
    const g = this.store.game();
    return g?.characters.find(c => c.nation === g.playerNation && c.role === role && c.alive && c.active) ?? null;
  }
  regionName(id: string) { return this.regions().find(r => r.id === id)?.name ?? id; }
  estateName(id: string) { return id === 'nobility' ? 'Nobility' : id === 'clergy' ? 'Clergy' : 'Burghers'; }
  words(s: string) { return (s ?? '').replace(/_/g, ' '); }
  color(v: number) { return v > 60 ? '#3fa66b' : v > 30 ? '#d9b45b' : '#c8453b'; }
  cmd(a: { type: string; target?: string; text?: string; amount?: number; province?: string }) { void this.store.command(a); }

  heirPrompt() {
    const name = prompt('Name an heir: a character id, a courtier\'s name, or a new name.');
    if (name?.trim()) this.cmd({ type: 'designate_heir', text: name.trim() });
  }
  privilege(estate: string, grant: boolean) {
    const text = grant ? prompt(`Which privilege for the ${estate}? (e.g. tax exemption, seats on the council, monopoly on salt)`, '') : '';
    if (grant && !text?.trim()) return;
    this.cmd({ type: grant ? 'estate_privilege' : 'revoke_privilege', target: estate, text: text?.trim() ?? '' });
  }
  explore() {
    if (!this.target()) return;
    this.cmd({ type: 'explore', text: this.target(), amount: this.funding() });
    this.target.set('');
  }
}
