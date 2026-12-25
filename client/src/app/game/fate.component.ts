import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { fmtMoney, GameStore } from '../game.store';
import { PortraitComponent } from '../shared/portrait.component';
import { IconComponent } from '../shared/icon.component';

/** The exile's command post: support at home, the war chest, foreign backers, and the moves that lead home. */
@Component({
  selector: 'wl-exile-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DecimalPipe, PortraitComponent, IconComponent],
  template: `
    @if (fate(); as f) {
      <section class="engraved exile">
        <header>
          @if (me(); as c) { <wl-portrait [c]="c" [size]="44" /> }
          <div>
            <span class="wr-label">In exile{{ host() ? ' \u00b7 ' + host() : '' }}</span>
            <h3>{{ me()?.name ?? 'The exile' }}</h3>
            <p>Since {{ since() }} \u00b7 {{ f.attempts }} return attempt{{ f.attempts === 1 ? '' : 's' }}</p>
          </div>
        </header>
        <div class="meter">
          <div class="lbl"><span>Support for your return</span><b>{{ f.support | number: '1.0-0' }}%</b></div>
          <div class="track"><i [style.width.%]="f.support" [class.ready]="f.support >= 45"></i><span class="mark" style="left:45%" title="Enough to try"></span></div>
          <p class="hint">{{ f.support >= 45 ? 'Enough to attempt a return. The army\u2019s loyalty and your backers decide the odds.' : 'Build it to 45% before you try to return.' }}</p>
        </div>
        <div class="facts">
          <span><wl-icon name="treasury" [size]="14" /> War chest {{ money(f.funds) }}</span>
          <span><wl-icon name="diplomacy" [size]="14" /> Backers: {{ backers() || 'none yet' }}</span>
        </div>
        <div class="acts">
          <button type="button" (click)="cmd('exile_rally')" [disabled]="f.funds <= 0 || store.busy()" title="Spend half your war chest on organisers at home">Rally supporters</button>
          <button type="button" (click)="cmd('exile_broadcast')" [disabled]="store.busy()" title="Raises support and unrest at home; the regime will want you silenced">Broadcast home</button>
          <div class="appeal">
            <select #who><option value="">Appeal to a government\u2026</option>
              @for (n of candidates(); track n.code) { <option [value]="n.code">{{ n.name }}</option> }
            </select>
            <button type="button" (click)="who.value && cmd('exile_appeal', who.value)" [disabled]="store.busy()">Appeal</button>
          </div>
          <button type="button" class="primary" (click)="ret()" [disabled]="f.support < 45 || store.busy()">Attempt to return</button>
          <button type="button" class="ghostly" (click)="giveUp()" [disabled]="store.busy()">Give up the struggle</button>
        </div>
      </section>
    }
  `,
  styles: `
    .exile { width: 330px; padding: 14px; animation: wr-in 0.3s ease-out; }
    header { display: flex; gap: 10px; align-items: center; }
    h3 { margin: 2px 0 0; font-family: var(--serif); font-size: 18px; color: var(--parchment); }
    header p { margin: 0; font-size: 11.5px; color: var(--muted); }
    .meter { margin-top: 10px; }
    .lbl { display: flex; justify-content: space-between; font-size: 12px; color: var(--text-2); }
    .lbl b { font-family: var(--serif); color: var(--brass-hi); font-size: 15px; }
    .track { position: relative; height: 8px; border-radius: 4px; background: #0d131c; border: 1px solid var(--line-2); margin-top: 4px; }
    .track i { display: block; height: 100%; border-radius: 4px; background: linear-gradient(90deg, #6b5226, var(--brass)); transition: width 0.6s; }
    .track i.ready { background: linear-gradient(90deg, #2f6b46, #6fcf8f); }
    .track .mark { position: absolute; top: -3px; bottom: -3px; width: 2px; background: var(--parchment); opacity: 0.7; }
    .hint { font-size: 11px; color: var(--faint); margin: 4px 0 0; }
    .facts { display: flex; flex-direction: column; gap: 3px; margin: 10px 0; font-size: 12px; color: var(--text-2); }
    .facts span { display: flex; gap: 6px; align-items: center; }
    .acts { display: flex; flex-direction: column; gap: 6px; }
    .appeal { display: flex; gap: 6px; } .appeal select { flex: 1; min-width: 0; }
    .ghostly { background: none !important; border: none !important; color: var(--faint) !important; font-size: 12px; text-decoration: underline; }
  `,
})
export class ExilePanelComponent {
  readonly store = inject(GameStore);
  readonly fate = computed(() => this.store.game()?.fate?.status === 'exile' ? this.store.game()!.fate! : null);
  readonly me = computed(() => { const g = this.store.game(); return g?.characters.find(c => c.id === g.fate?.fallen) ?? null; });
  readonly host = computed(() => { const g = this.store.game(); return g?.fate?.host ? g.nations[g.fate.host]?.name ?? '' : ''; });
  readonly backers = computed(() => { const g = this.store.game(); return (g?.fate?.backers ?? []).map(b => g!.nations[b]?.name ?? b).join(', '); });
  readonly since = computed(() => { const g = this.store.game(); const t = g?.fate?.since ?? 0; return g?.history.find(r => r.turn === t)?.date ?? `turn ${t}`; });
  readonly candidates = computed(() => {
    const g = this.store.game();
    if (!g) return [];
    return Object.values(g.nations).filter(n => n.alive && n.code !== g.playerNation && !(g.fate?.backers ?? []).includes(n.code)).sort((a, b) => b.gdp - a.gdp).slice(0, 40);
  });
  money(v: number) { return fmtMoney(v); }
  cmd(type: string, target?: string) { void this.store.command({ type, target }); }
  ret() { if (confirm('Attempt to return to power? If it fails, your support collapses, and you could be killed.')) this.cmd('exile_return'); }
  giveUp() { if (confirm('Give up the struggle and end the game?')) this.cmd('exile_give_up'); }
}

/** History's verdict when the game ends: a dossier with the leader's portrait, legacy score and epilogue. */
@Component({
  selector: 'wl-epilogue',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [PortraitComponent],
  template: `
    @if (fate(); as f) {
      @if (!hidden()) {
        <div class="veil">
          <article class="dossier book">
            <p class="kicker">The verdict of history</p>
            @if (leader(); as c) { <div class="frame"><wl-portrait [c]="c" [size]="120" /></div> }
            <h1>{{ leader()?.name ?? store.player()?.name }}</h1>
            <p class="role">{{ leader()?.title }} of {{ store.player()?.name }}</p>
            <div class="score">
              <svg viewBox="0 0 120 70" width="180" height="105">
                <path d="M10 62 A50 50 0 0 1 110 62" fill="none" stroke="#c9b38a" stroke-width="9" stroke-linecap="round" />
                <path [attr.d]="arc(f.legacy)" fill="none" stroke="#7a2a1a" stroke-width="9" stroke-linecap="round" />
                <text x="60" y="58" text-anchor="middle" font-family="Palatino Linotype, Georgia, serif" font-size="24" font-weight="700" fill="#2a1d0d">{{ f.legacy }}</text>
              </svg>
              <span>Legacy</span>
            </div>
            <h2>\u201c{{ capital(f.verdict) }}\u201d</h2>
            @for (p of paragraphs(); track $index) { <p class="para">{{ p }}</p> }
            @if (f.log.length) {
              <h4>A life in power</h4>
              <ol class="life">@for (e of f.log; track $index) { <li><b>{{ e.date }}</b> {{ e.text }}</li> }</ol>
            }
            <div class="btns">
              <button type="button" class="primary" (click)="store.leave()">Back to the menu</button>
              <button type="button" (click)="hidden.set(true)">Look at the map</button>
            </div>
          </article>
        </div>
      } @else {
        <button type="button" class="reopen primary" (click)="hidden.set(false)">The game has ended \u00b7 read the verdict</button>
      }
    }
  `,
  styles: `
    .veil { position: fixed; inset: 0; z-index: 40; background: radial-gradient(ellipse at center, rgba(10,8,5,0.75), rgba(0,0,0,0.92)); display: grid; place-items: center; animation: wr-in 0.6s ease-out; }
    .book { width: min(620px, 92vw); max-height: 90vh; overflow-y: auto; text-align: center; padding: 28px 36px; }
    .kicker { font: 600 11px var(--sans); letter-spacing: 0.3em; text-transform: uppercase; color: #7a5a2a; margin: 0 0 12px; }
    .frame { display: inline-block; padding: 6px; border: 2px solid #8a6a2f; border-radius: 50%; }
    h1 { margin: 10px 0 0; font-size: 30px; } .role { margin: 0; color: #5a4628; font-style: italic; }
    .score { display: flex; flex-direction: column; align-items: center; margin: 8px 0 -6px; }
    .score span { font: 600 10px var(--sans); letter-spacing: 0.2em; text-transform: uppercase; color: #7a5a2a; margin-top: -8px; }
    h2 { font-size: 22px; margin: 14px 0 10px; font-style: italic; }
    .para { font-family: var(--serif); font-size: 15px; line-height: 1.6; text-align: left; margin: 0 0 10px; }
    h4 { margin: 18px 0 6px; font-variant: small-caps; letter-spacing: 0.1em; }
    .life { text-align: left; font-size: 13px; padding-left: 20px; margin: 0; } .life b { color: #7a2a1a; font-weight: 600; margin-right: 4px; }
    .btns { display: flex; gap: 10px; justify-content: center; margin-top: 20px; }
    .reopen { position: fixed; left: 50%; bottom: 70px; transform: translateX(-50%); z-index: 30; }
  `,
})
export class EpilogueComponent {
  readonly store = inject(GameStore);
  readonly hidden = signal(false);
  readonly fate = computed(() => this.store.game()?.fate?.status === 'ended' ? this.store.game()!.fate! : null);
  readonly leader = computed(() => { const g = this.store.game(); return g?.characters.find(c => c.id === (g.fate?.fallen || g.playerCharacterId)) ?? null; });
  readonly paragraphs = computed(() => (this.fate()?.epilogue ?? '').split(/\n\n+/).filter(Boolean));
  capital(s: string) { return s ? s[0].toUpperCase() + s.slice(1) : s; }
  arc(v: number) {
    const a = Math.PI * (1 - Math.max(0.01, Math.min(1, v / 100)));
    return `M10 62 A50 50 0 0 1 ${60 + 50 * Math.cos(a)} ${62 - 50 * Math.sin(a)}`;
  }
}
