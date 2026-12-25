import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { PercentPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { GameStore, fmtMoney, fmtTroops } from '../game.store';
import { Province } from '../models';

const BASE_LABEL: Record<string, [string, string]> = { land: ['Army base', 'Garrison'], naval: ['Naval base', 'Harbour'], air: ['Air base', 'Watch-fort'] };
const OP_KIND: Record<string, string> = { offensive: 'Offensive', siege: 'Siege', landing: 'Landing', raid: 'Raid', defend: 'Defence', withdraw: 'Withdrawal' };

/** Operations, bases, foreign requests and troops lent abroad: the Military tab beneath the army list. */
@Component({
  selector: 'wl-forces-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, PercentPipe],
  template: `
    @if (requests().length) {
      <h3>Requests awaiting your answer</h3>
      @for (r of requests(); track r.id) {
        <div class="item ask">
          <div><b>{{ store.nationName(r.owner) }}</b> asks for a {{ baseLabel(r.kind).toLowerCase() }} at {{ store.provinceName(r.province) }}
            <span class="muted">({{ money(r.rent) }} a month in rent)</span></div>
          <div class="btns">
            <button type="button" class="tiny primary" (click)="answer(r.id, 1)">Accept</button>
            <button type="button" class="tiny" (click)="answer(r.id, 0)">Refuse</button>
          </div>
        </div>
      }
    }

    <h3>Operations</h3>
    @for (o of myOps(); track o.id) {
      <div class="item" [class.done]="o.status !== 'active'">
        <div class="row"><b>{{ o.name }}</b><span class="tag" [class]="'tag s-' + o.status">{{ o.status === 'active' ? opKind(o.kind) : o.status }}</span></div>
        <div class="small">{{ opKind(o.kind) }} → {{ store.provinceName(o.target) }} · {{ o.armies.length }} {{ o.armies.length === 1 ? 'army' : 'armies' }} · odds at launch {{ o.odds | percent }}</div>
        <div class="small muted">{{ o.progress }}</div>
        @if (o.status === 'active') { <div class="btns"><button type="button" class="tiny" (click)="cancel(o.id)">Call off</button></div> }
      </div>
    } @empty { <p class="muted small">No operations. Tick armies above and press Plan operation, then pick its kind: offensive, siege, landing, raid, defence or withdrawal.</p> }

    <h3>{{ m() ? 'Garrisons and harbours' : 'Bases' }}</h3>
    @for (b of myBases(); track b.id) {
      <div class="item">
        <div class="row"><b>{{ baseLabel(b.kind) }} at {{ store.provinceName(b.province) }}</b>
          <span class="muted small">{{ b.host === me() ? 'home' : store.nationName(b.host) }}</span></div>
        <div class="small muted">{{ b.host === me() ? 'Supply hub' : 'Supply, passage and a place to station troops · rent ' + money(b.rent) + '/month' }}</div>
        <div class="btns"><button type="button" class="tiny" (click)="close(b.id, 'Close')">Close</button></div>
      </div>
    }
    @for (b of hosted(); track b.id) {
      <div class="item foreign">
        <div class="row"><b>{{ store.nationName(b.owner) }} {{ baseLabel(b.kind).toLowerCase() }} at {{ store.provinceName(b.province) }}</b></div>
        <div class="small muted">Pays you {{ money(b.rent) }} a month</div>
        <div class="btns"><button type="button" class="tiny danger" (click)="close(b.id, 'Evict')">Evict</button></div>
      </div>
    }
    @if (!myBases().length && !hosted().length) { <p class="muted small">No bases. Select a province (yours or a friend's) and use the Base section to open one.</p> }

    <h3>Expeditionary forces</h3>
    @for (a of lentOut(); track a.id) {
      <div class="item"><div class="row"><b>{{ a.name }}</b><span>{{ troops(a.strength) }}</span></div>
        <div class="small muted">Serving {{ store.nationName(a.owner) }} at {{ store.provinceName(a.province) }}; you pay its upkeep.</div>
        <div class="btns"><button type="button" class="tiny" (click)="recall(a.id)">Recall</button></div></div>
    }
    @for (a of lentIn(); track a.id) {
      <div class="item foreign"><div class="row"><b>{{ a.name }}</b><span>{{ troops(a.strength) }}</span></div>
        <div class="small muted">From {{ store.nationName(a.lentBy!) }}, under your command (listed with your armies).</div></div>
    }
    <div class="send">
      <select [ngModel]="sendTo()" (ngModelChange)="sendTo.set($event)">
        <option value="">Send troops to…</option>
        @for (f of friends(); track f.code) { <option [value]="f.code">{{ f.name }}{{ f.atWar ? ' (at war)' : '' }}</option> }
      </select>
      <input type="number" min="1" [step]="m() ? 1 : 5" [ngModel]="sendAmount()" (ngModelChange)="sendAmount.set($event)" title="thousand troops" />
      <button type="button" [disabled]="!sendTo()" (click)="send()">Send</button>
    </div>
    <p class="muted small">A detachment from your largest free army sails to their capital and fights under their command; you keep paying for it and can recall it.</p>
  `,
  styles: `
    h3 { font-size: 12px; text-transform: uppercase; letter-spacing: 0.1em; color: #a89f8a; margin: 16px 0 6px; }
    .item { background: #172238; border: 1px solid #243251; border-radius: 8px; padding: 7px 9px; margin-bottom: 6px; font-size: 13px; }
    .item.done { opacity: 0.65; } .item.foreign { border-left: 3px solid #6b9aa8; } .item.ask { border-left: 3px solid #c9a35b; }
    .row { display: flex; justify-content: space-between; gap: 8px; align-items: baseline; }
    .btns { display: flex; gap: 6px; margin-top: 5px; }
    .small { font-size: 12px; } .muted { color: #8b96ab; }
    .tag { font-size: 10px; text-transform: uppercase; padding: 1px 6px; border-radius: 6px; background: #24324f; }
    .tag.s-succeeded { background: #2f5d3d; } .tag.s-failed { background: #6a2b2b; } .tag.s-cancelled { background: #3b3f4a; }
    .send { display: flex; gap: 6px; } .send select { flex: 1; min-width: 0; } .send input { width: 64px; }
  `,
})
export class ForcesPanelComponent {
  readonly store = inject(GameStore);
  readonly money = fmtMoney;
  readonly troops = fmtTroops;
  readonly sendTo = signal('');
  readonly sendAmount = signal(10);
  readonly m = this.store.medieval;
  readonly me = computed(() => this.store.game()?.playerNation ?? '');
  readonly myOps = computed(() => (this.store.game()?.operations ?? []).filter(o => o.owner === this.me()).sort((a, b) => Number(b.status === 'active') - Number(a.status === 'active') || b.startTurn - a.startTurn));
  readonly bases = computed(() => this.store.game()?.bases ?? []);
  readonly myBases = computed(() => this.bases().filter(b => b.owner === this.me() && b.status === 'active'));
  readonly hosted = computed(() => this.bases().filter(b => b.host === this.me() && b.owner !== this.me() && b.status === 'active'));
  readonly requests = computed(() => this.bases().filter(b => b.host === this.me() && b.status === 'offered'));
  readonly lentOut = computed(() => (this.store.game()?.armies ?? []).filter(a => a.lentBy === this.me()));
  readonly lentIn = computed(() => (this.store.game()?.armies ?? []).filter(a => a.owner === this.me() && a.lentBy));
  readonly friends = computed(() => {
    const g = this.store.game();
    if (!g) return [];
    const me = g.playerNation;
    const allied = new Set(g.treaties.filter(t => t.type === 'alliance' && (t.a === me || t.b === me)).map(t => (t.a === me ? t.b : t.a)));
    const atWar = new Set(g.wars.flatMap(w => [...w.attackers, ...w.defenders]));
    return Object.values(g.nations).filter(n => n.alive && n.code !== me && (allied.has(n.code) || this.store.opinion(me, n.code) > 10))
      .map(n => ({ code: n.code, name: n.name, atWar: atWar.has(n.code) }))
      .sort((a, b) => Number(b.atWar) - Number(a.atWar) || a.name.localeCompare(b.name));
  });

  baseLabel(kind: string) { return (BASE_LABEL[kind] ?? BASE_LABEL['land'])[this.m() ? 1 : 0]; }
  opKind(k: string) { return OP_KIND[k] ?? k; }
  answer(id: string, yes: number) { void this.store.command({ type: 'answer_request', text: id, amount: yes }); }
  cancel(id: string) { void this.store.command({ type: 'cancel_operation', text: id }); }
  close(id: string, verb: string) { if (confirm(`${verb} this base?`)) void this.store.command({ type: 'close_base', text: id }); }
  recall(army: string) { void this.store.command({ type: 'recall_army', army }); }
  send() { void this.store.command({ type: 'send_troops', target: this.sendTo(), amount: +this.sendAmount() }); this.sendTo.set(''); }
}

/** Resource extraction, concessions and basing for one province (the Province tab). */
@Component({
  selector: 'wl-province-holdings',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule],
  template: `
    @if (p(); as p) {
      <h3>{{ m() ? 'Mines, fields and charters' : 'Resources and investment' }}</h3>
      <p class="small">{{ resName(p.resource) }} · extraction level <b>{{ p.rgo ?? 0 }}</b> / 5
        @if ((p.rgo ?? 0) > 0) { <span class="muted">(+{{ boost(p) }}% output)</span> }</p>
      @if (concession(); as c) {
        <p class="small con">{{ c.name }}: level {{ c.level }}, {{ money(c.lastDividend) }} a month to {{ store.nationName(c.investor) }}
          (earned {{ money(c.earned) }} so far)</p>
      }
      <div class="btns">
        @if (mine(p)) {
          <button type="button" class="tiny" [disabled]="(p.rgo ?? 0) >= 5" (click)="extract(p)">Expand extraction ({{ money(cost(p)) }})</button>
          @if (concession(); as c) { @if (c.investor !== me()) {
            <button type="button" class="tiny danger" (click)="nationalise(c.id, c.invested)">Nationalise</button>
          } }
        } @else if (p.owner && p.owner === p.controller) {
          <select [ngModel]="levels()" (ngModelChange)="levels.set(+$event)">
            @for (l of [1, 2, 3]; track l) { <option [value]="l">{{ l }} level{{ l > 1 ? 's' : '' }} ({{ money(cost(p) * l) }})</option> }
          </select>
          <button type="button" class="tiny" [disabled]="(p.rgo ?? 0) >= 5 || (!!concession() && concession()!.investor !== me())" (click)="buy(p)">{{ concession()?.investor === me() ? 'Expand' : 'Buy' }} {{ m() ? 'charter' : 'concession' }}</button>
        }
      </div>

      @if (p.owner && p.owner === p.controller) {
        <h3>{{ m() ? 'Garrison' : 'Base' }}</h3>
        @if (bases().length) {
          @for (b of bases(); track b.id) { <p class="small">{{ store.nationName(b.owner) }} {{ label(b.kind).toLowerCase() }}{{ b.status === 'offered' ? ' (requested)' : '' }}</p> }
        }
        @if (!myBase()) {
          <div class="btns">
            <select [ngModel]="kind()" (ngModelChange)="kind.set($event)">
              <option value="land">{{ label('land') }}</option>
              @if (p.coastal) { <option value="naval">{{ label('naval') }}</option> }
              @if (!m()) { <option value="air">{{ label('air') }}</option> }
            </select>
            <button type="button" class="tiny" (click)="base(p)">{{ mine(p) ? 'Build supply hub' : 'Request base from ' + store.nationName(p.owner) }}</button>
          </div>
        }
      }
    }
  `,
  styles: `
    h3 { font-size: 12px; text-transform: uppercase; letter-spacing: 0.1em; color: #a89f8a; margin: 14px 0 6px; }
    .small { font-size: 12px; margin: 3px 0; } .muted { color: #8b96ab; }
    .con { background: #172238; border-left: 3px solid #c9a35b; padding: 4px 8px; border-radius: 6px; }
    .btns { display: flex; gap: 6px; flex-wrap: wrap; align-items: center; }
  `,
})
export class ProvinceHoldingsComponent {
  readonly store = inject(GameStore);
  readonly province = input.required<string>();
  readonly money = fmtMoney;
  readonly m = this.store.medieval;
  readonly levels = signal(1);
  readonly kind = signal('land');
  readonly me = computed(() => this.store.game()?.playerNation ?? '');
  readonly p = computed(() => this.store.game()?.provinces[this.province()] ?? null);
  readonly concession = computed(() => (this.store.game()?.concessions ?? []).find(c => c.province === this.province() && c.status === 'active') ?? null);
  readonly bases = computed(() => (this.store.game()?.bases ?? []).filter(b => b.province === this.province() && b.owner !== b.host));
  readonly myBase = computed(() => (this.store.game()?.bases ?? []).some(b => b.province === this.province() && b.owner === this.me()));

  mine(p: Province) { return p.owner === this.me() && p.controller === this.me(); }
  label(kind: string) { return (BASE_LABEL[kind] ?? BASE_LABEL['land'])[this.m() ? 1 : 0]; }
  boost(p: Province) { return ((p.rgo ?? 0) * (p.resource === 'none' ? 3 : 7)).toFixed(0); }
  cost(p: Province) { return Math.max(this.m() ? 0.002 : 0.3, p.gdp * 0.08); }
  resName(r: string) { return !r || r === 'none' ? 'No notable resource' : r.replace('_', ' ').replace(/^./, c => c.toUpperCase()); }
  extract(p: Province) { void this.store.command({ type: 'invest', province: p.id, text: 'extraction' }); }
  buy(p: Province) { void this.store.command({ type: 'buy_concession', province: p.id, amount: this.levels() }); }
  nationalise(id: string, invested: number) {
    const pay = confirm(`Pay compensation (half the ${fmtMoney(invested)} invested)? OK = compensate, Cancel = seize it outright.`);
    if (!pay && !confirm('Seize the concession without compensation? The investor will be furious.')) return;
    void this.store.command({ type: 'nationalize', text: id, amount: pay ? invested / 2 : 0 });
  }
  base(p: Province) { void this.store.command({ type: 'establish_base', target: p.owner, province: p.id, text: this.kind() }); }
}

/** Concessions the player holds abroad, foreign ones at home, and offers to answer (the Trade tab). */
@Component({
  selector: 'wl-holdings',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [],
  template: `
    @if (offers().length || abroad().length || athome().length) {
      <h3>{{ store.medieval() ? 'Charters and concessions' : 'Foreign investment (concessions)' }}</h3>
      @for (c of offers(); track c.id) {
        <div class="item ask">
          <div><b>{{ store.nationName(c.investor) }}</b> offers {{ money(c.invested) }} to develop {{ store.provinceName(c.province) }}'s {{ c.resource.replace('_', ' ') }}
            <span class="muted">(you get 15% now and the extra output; they take half of it)</span></div>
          <div class="btns">
            <button type="button" class="tiny primary" (click)="answer(c.id, 1)">Accept</button>
            <button type="button" class="tiny" (click)="answer(c.id, 0)">Refuse</button>
          </div>
        </div>
      }
      @for (c of abroad(); track c.id) {
        <div class="item"><div class="row"><b>{{ c.name }}</b><span>+{{ money(c.lastDividend) }}/mo</span></div>
          <div class="small muted">Level {{ c.level }} · invested {{ money(c.invested) }} · earned {{ money(c.earned) }}</div></div>
      }
      @for (c of athome(); track c.id) {
        <div class="item foreign"><div class="row"><b>{{ c.name }}</b><span>−{{ money(c.lastDividend) }}/mo abroad</span></div>
          <div class="small muted">Level {{ c.level }}. Nationalise it from the province's page.</div></div>
      }
    }
  `,
  styles: `
    h3 { font-size: 12px; text-transform: uppercase; letter-spacing: 0.1em; color: #a89f8a; margin: 16px 0 6px; }
    .item { background: #172238; border: 1px solid #243251; border-radius: 8px; padding: 7px 9px; margin-bottom: 6px; font-size: 13px; }
    .item.foreign { border-left: 3px solid #6b9aa8; } .item.ask { border-left: 3px solid #c9a35b; }
    .row { display: flex; justify-content: space-between; gap: 8px; } .btns { display: flex; gap: 6px; margin-top: 5px; }
    .small { font-size: 12px; } .muted { color: #8b96ab; }
  `,
})
export class HoldingsComponent {
  readonly store = inject(GameStore);
  readonly money = fmtMoney;
  readonly me = computed(() => this.store.game()?.playerNation ?? '');
  readonly all = computed(() => this.store.game()?.concessions ?? []);
  readonly offers = computed(() => this.all().filter(c => c.status === 'offered' && c.host === this.me()));
  readonly abroad = computed(() => this.all().filter(c => c.status === 'active' && c.investor === this.me()));
  readonly athome = computed(() => this.all().filter(c => c.status === 'active' && c.host === this.me()));
  answer(id: string, yes: number) { void this.store.command({ type: 'answer_request', text: id, amount: yes }); }
}
