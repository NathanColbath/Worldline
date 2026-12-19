import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { GameStore } from '../game.store';
import { Resolution } from '../models';
import { FlagComponent } from '../shared/flag.component';

/** The World Assembly (resolutions and votes) and trade blocs. Shown at the top of the Diplomacy tab. */
@Component({
  selector: 'wl-world-bodies',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FlagComponent],
  template: `
    @if (store.game(); as g) {
      <h3>World Assembly</h3>
      @for (r of open(); track r.id) {
        <div class="res">
          <div class="txt"><wl-flag [svg]="store.flagOf(r.proposedBy)" style="--flag-w: 16px" /> {{ r.text }}</div>
          <div class="vote">
            <span class="muted small">Your vote:</span>
            @for (v of ['yes', 'no', 'abstain']; track v) {
              <button type="button" [class.sel]="(r.votes[g.playerNation] ?? 'abstain') === v" (click)="vote(r, v)" [disabled]="store.busy()">{{ v }}</button>
            }
          </div>
        </div>
      } @empty { <p class="muted small">Nothing on the floor. The assembly sits every three months; you can table a resolution any time.</p> }

      <div class="propose">
        <select [value]="type()" (change)="type.set($any($event.target).value)">
          <option value="condemn">Condemn</option><option value="sanctions">Sanctions on</option><option value="arms_embargo">Arms embargo on</option>
          <option value="ceasefire">Ceasefire in a war involving</option><option value="climate">Climate accord</option>
        </select>
        @if (type() !== 'climate') {
          <select [value]="target()" (change)="target.set($any($event.target).value)">
            <option value="">nation\u2026</option>
            @for (n of nations(); track n.code) { <option [value]="n.code">{{ n.name }}</option> }
          </select>
        }
        <button type="button" (click)="propose()" [disabled]="store.busy() || (type() !== 'climate' && !target())">Table</button>
      </div>

      @if (past().length) {
        <ul class="past">
          @for (r of past(); track r.id) {
            <li [class]="r.status"><b>{{ r.status === 'vetoed' ? 'Vetoed by ' + store.nationName(r.vetoedBy) : r.status }}</b> {{ r.text }} <span class="muted">({{ r.yes }}\u2013{{ r.no }})</span></li>
          }
        </ul>
      }

      <h3>Trade blocs</h3>
      @if (myBloc(); as b) {
        <p class="small">Member of the <b>{{ b.name }}</b> ({{ b.members.length }} members): trade inside the bloc flows 50% more easily.
          <button type="button" class="tiny" (click)="leave()">Leave</button></p>
      }
      @for (b of blocs(); track b.id) {
        <div class="bloc">
          <strong>{{ b.name }}</strong>
          <span class="flags">@for (m of b.members.slice(0, 14); track m) { <wl-flag [svg]="store.flagOf(m)" style="--flag-w: 14px" [title]="store.nationName(m)" /> }{{ b.members.length > 14 ? ' +' + (b.members.length - 14) : '' }}</span>
          @if (!myBloc()) { <button type="button" class="tiny" (click)="join(b.id)" [disabled]="store.busy()" [title]="b.democraciesOnly ? 'Democracies only; members must like you (average opinion 30+)' : 'Members must like you (average opinion 30+)'">Apply</button> }
        </div>
      }
    }
  `,
  styles: `
    h3 { font-size: 12px; text-transform: uppercase; letter-spacing: 0.12em; color: #9aa6bd; margin: 16px 0 8px; }
    .res { background: #16213a; border-radius: 8px; padding: 7px 9px; margin-bottom: 5px; }
    .txt { font-size: 12.5px; display: flex; gap: 6px; align-items: flex-start; }
    .vote { display: flex; gap: 4px; align-items: center; margin-top: 5px; }
    .vote button { font-size: 11px; padding: 1px 9px !important; } .vote .sel { background: #2c3d5e !important; border-color: #d9b45b !important; color: #fff !important; }
    .propose { display: flex; gap: 4px; margin: 6px 0; } .propose select { flex: 1; min-width: 0; font-size: 12px; }
    .past { list-style: none; padding: 0; margin: 4px 0; font-size: 11.5px; } .past li { padding: 2px 0; }
    .past .passed b { color: #8fdca8; } .past .failed b { color: #9aa6bd; } .past .vetoed b { color: #ef8a7a; }
    .bloc { display: grid; grid-template-columns: 1fr auto; gap: 2px 6px; align-items: center; padding: 4px 0; border-top: 1px solid #1d2840; }
    .bloc strong { font-size: 12.5px; } .flags { grid-column: 1; display: flex; flex-wrap: wrap; gap: 2px; font-size: 11px; color: #8994a9; align-items: center; }
    .bloc .tiny { grid-row: 1 / 3; grid-column: 2; }
    .tiny { font-size: 11px; padding: 2px 9px !important; }
    .muted { color: #8994a9; } .small { font-size: 11.5px; }
  `,
})
export class WorldBodiesComponent {
  readonly store = inject(GameStore);
  readonly type = signal('condemn');
  readonly target = signal('');

  readonly open = computed(() => (this.store.game()?.bodies?.resolutions ?? []).filter(r => r.status === 'voting'));
  readonly past = computed(() => (this.store.game()?.bodies?.resolutions ?? []).filter(r => r.status !== 'voting').slice(-5).reverse());
  readonly blocs = computed(() => this.store.game()?.bodies?.blocs ?? []);
  readonly myBloc = computed(() => this.blocs().find(b => b.members.includes(this.store.game()?.playerNation ?? '')) ?? null);
  readonly nations = computed(() => {
    const g = this.store.game();
    if (!g) return [];
    const list = Object.values(g.nations).filter(n => n.alive && n.code !== g.playerNation);
    return this.type() === 'ceasefire' ? list.filter(n => g.wars.some(w => w.attackers.includes(n.code) || w.defenders.includes(n.code))) : list.sort((a, b) => a.name.localeCompare(b.name));
  });

  vote(r: Resolution, v: string) { void this.store.command({ type: 'vote_resolution', target: r.id, text: v }); }
  propose() { void this.store.command({ type: 'propose_resolution', text: this.type(), target: this.target() }); }
  join(id: string) { void this.store.command({ type: 'join_bloc', text: id }); }
  leave() { if (confirm('Leave the bloc? Members will resent it.')) void this.store.command({ type: 'leave_bloc' }); }
}
