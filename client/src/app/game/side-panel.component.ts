import { ForcesPanelComponent, ProvinceHoldingsComponent } from './forces.component';
import { TradePanelComponent } from './trade-panel.component';
import { PolicyPanelComponent } from './policy-panel.component';
import { NavyPanelComponent } from './navy-panel.component';
import { ResearchPanelComponent } from './research-panel.component';
import { IntelPanelComponent } from './intel-panel.component';
import { WorldBodiesComponent } from './world-bodies.component';
import { AirPanelComponent } from './air-panel.component';
import { AirForcePanelComponent } from './airforce-panel.component';
import { RealmPanelComponent } from './realm-panel.component';
import { CommandPanelComponent } from './command-panel.component';
import { OrderOfBattleComponent } from './order-of-battle.component';
import { PressurePanelComponent } from './pressure-panel.component';
import { LineChartComponent } from '../shared/line-chart.component';
import { GOODS } from '../models';
import { ChangeDetectionStrategy, Component, computed, effect, inject, signal } from '@angular/core';
import { DecimalPipe, PercentPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { GameStore, Tab, fmtMoney, fmtPop, fmtTroops } from '../game.store';
import { Nation } from '../models';
import { AdvisorPanelComponent } from './advisor-panel.component';
import { GovernmentPanelComponent } from './government-panel.component';
import { FlagComponent } from '../shared/flag.component';
import { IconComponent } from '../shared/icon.component';
import { RivalsPanelComponent } from './rivals-panel.component';
import { MoneyPanelComponent } from './money-panel.component';
import { OpinionPanelComponent } from './opinion-panel.component';
import { WarEffortComponent } from './war-effort.component';

@Component({
  selector: 'wl-side-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [IconComponent, RivalsPanelComponent, MoneyPanelComponent, OpinionPanelComponent, WarEffortComponent, ForcesPanelComponent, ProvinceHoldingsComponent, RealmPanelComponent, FormsModule, DecimalPipe, PercentPipe, AdvisorPanelComponent, GovernmentPanelComponent, FlagComponent, TradePanelComponent, PolicyPanelComponent, NavyPanelComponent, LineChartComponent, ResearchPanelComponent, IntelPanelComponent, WorldBodiesComponent, AirPanelComponent, AirForcePanelComponent, CommandPanelComponent, OrderOfBattleComponent, PressurePanelComponent],
  template: `
    <nav class="groups">
      @for (gr of groups(); track gr.id) {
        <button type="button" class="grp" [class.on]="group().id === gr.id" (click)="store.tab.set(gr.tabs[0].id)" [title]="gr.blurb">
          <wl-icon [name]="gr.icon" [size]="20" /><span>{{ gr.label }}</span>
          @if (gr.badge) { <b class="badge">{{ gr.badge }}</b> }
        </button>
      }
    </nav>
    <div class="subnav">
      <p class="blurb">{{ group().blurb }}</p>
      @if (group().tabs.length > 1) {
        <div class="subtabs">
          @for (t of group().tabs; track t.id) {
            <button type="button" [class.on]="store.tab() === t.id" (click)="store.tab.set(t.id)">{{ t.label }}</button>
          }
        </div>
      }
    </div>
    <div class="body">
      @if (store.game(); as g) {
        @switch (store.tab()) {

          @case ('advisor') { <wl-advisor-panel /> }
          @case ('rivals') { <wl-rivals-panel /> }
          @case ('economy') { <wl-money-panel /> }
          @case ('opinion') { <wl-opinion-panel /> }
          @case ('warfare') { <wl-war-effort /> }
          @case ('government') { <wl-government-panel [code]="store.selectedNation()" /> }

          <!-- ================= NATION ================= -->
          @case ('nation') {
            @if (store.player(); as n) {
              <div class="head"><wl-flag [svg]="n.flag" style="--flag-w: 36px" /><h2>{{ n.name }}</h2></div>
              <p class="muted">{{ gov(n.government) }}{{ n.leader ? ' · ' + n.leader : '' }}</p>
              <div class="stats">
                <div><span>{{ m() ? 'Wealth' : 'GDP' }}</span><strong>{{ money(n.gdp) }}</strong><em [class.neg]="n.annualGrowth < 0">{{ n.annualGrowth >= 0 ? '+' : '' }}{{ n.annualGrowth | number: '1.1-1' }}%/yr</em></div>
                <div><span>Population</span><strong>{{ pop(n.population) }}</strong></div>
                <div><span>Treasury</span><strong>{{ money(n.treasury) }}</strong></div>
                <div><span>Debt</span><strong>{{ money(n.debt) }}</strong><em>{{ n.debt / n.gdp | percent }} of {{ m() ? 'wealth' : 'GDP' }}</em></div>
                <div><span>{{ m() ? 'Men under arms' : 'Armed forces' }}</span><strong>{{ troops(armySize()) }}</strong><em>quality {{ n.militaryQuality | number: '1.2-2' }}</em></div>
                <div><span>Manpower</span><strong>{{ troops(n.manpower) }}</strong><em>of {{ troops(n.manpowerCap) }}</em></div>
              </div>
              <div class="bar"><label>Stability <b>{{ n.stability | number: '1.0-0' }}</b></label><div><i [style.width.%]="n.stability" [style.background]="barColor(n.stability)"></i></div></div>
              <div class="bar"><label>War support <b>{{ n.warSupport | number: '1.0-0' }}</b></label><div><i [style.width.%]="n.warSupport" style="background:#b78b4a"></i></div></div>
              @if (m()) { <wl-realm-panel /> }

              <h3>Monthly budget</h3>
              <table class="budget">
                <tr><td>Tax revenue</td><td>{{ money(n.lastBudget.revenue) }}</td></tr>
                <tr><td>Trade income</td><td>{{ money(n.lastBudget.trade) }}</td></tr>
                <tr><td>{{ m() ? 'Court and administration' : 'Civil spending' }}</td><td class="neg">{{ money(-n.lastBudget.civil) }}</td></tr>
                <tr><td>Military upkeep</td><td class="neg">{{ money(-n.lastBudget.military) }}</td></tr>
                <tr><td>Debt interest</td><td class="neg">{{ money(-n.lastBudget.interest) }}</td></tr>
                <tr><td>Investment</td><td class="neg">{{ money(-n.lastBudget.investment) }}</td></tr>
                @if (n.lastBudget.policies) { <tr><td>Policies</td><td class="neg">{{ money(-n.lastBudget.policies) }}</td></tr> }
                @if (n.lastBudget.research) { <tr><td title="Research spending above the 1% of GDP inside civil spending">Research (above 1%)</td><td [class.neg]="n.lastBudget.research > 0">{{ money(-n.lastBudget.research) }}</td></tr> }
                <tr class="total"><td>Balance</td><td [class.neg]="n.lastBudget.net < 0">{{ money(n.lastBudget.net) }}</td></tr>
              </table>

              <h3>Policy</h3>
              <label class="slider">Taxes {{ tax() | percent: '1.0-0' }} of {{ m() ? 'wealth' : 'GDP' }}
                <input type="range" min="0.03" [max]="m() ? 0.3 : 0.6" step="0.01" [ngModel]="tax()" (ngModelChange)="tax.set($event)" (change)="setTax()" />
              </label>
              <label class="slider">{{ m() ? 'Court spending' : 'Civil spending' }} {{ spend() | percent: '1.0-0' }} of {{ m() ? 'wealth' : 'GDP' }}
                <input type="range" min="0.05" max="0.5" step="0.01" [ngModel]="spend()" (ngModelChange)="spend.set($event)" (change)="setSpend()" />
              </label>
              <p class="muted small">{{ m() ? 'Heavy taxes fill the coffers but anger the nobles and towns. A lavish court buys loyalty.' : 'Higher taxes fill the treasury but cost stability and growth. Spending buys stability.' }}</p>

              @if (n.goals) { <h3>{{ m() ? 'Ambitions' : 'National goals' }}</h3><p class="goals">{{ n.goals }}</p> }

              @if (myLoans().length) {
                <h3>Loans</h3>
                @for (l of myLoans(); track l.id) {
                  <div class="row-line"><span>{{ l.borrower === g.playerNation ? 'Owe ' + store.nationName(l.lender) : store.nationName(l.borrower) + ' owes you' }}</span>
                    <b [class.neg]="l.borrower === g.playerNation">{{ l.borrower === g.playerNation ? '-' : '+' }}{{ money(l.instalment) }}/mo</b></div>
                  <p class="muted small">{{ money(l.principal) }} at {{ l.rate | percent: '1.0-1' }} · {{ l.monthsLeft }} of {{ l.months }} months left</p>
                }
              }
              @if (myEffects().length) {
                <h3>Ongoing effects</h3>
                @for (e of myEffects(); track $index) {
                  <div class="row-line"><span>{{ e.reason || e.stat }}</span><b [class.neg]="e.sign < 0">{{ e.label }}</b></div>
                  <p class="muted small">{{ e.monthsLeft }} months left</p>
                }
              }
              @if (g.commitments?.length) {
                <h3>Promises in force</h3>
                @for (c of g.commitments; track c.turn + c.summary) {
                  <p class="small"><b>{{ store.nationName(c.nation) }}:</b> {{ c.summary }} <span class="muted">({{ c.until - g.turn }} months left)</span></p>
                }
              }

              <h3>Grand schemes</h3>
              @for (s of mySchemes(); track s.id) {
                <div class="scheme">
                  <div class="scheme-head"><strong>{{ s.name }}</strong><em>{{ kindLabel(s.kind) }}</em>
                    @if (s.status === 'building') { <button type="button" class="tiny-link" (click)="cancelScheme(s.name)">abandon</button> }
                  </div>
                  <div class="bar thin"><div><i [style.width.%]="100 * (s.months - s.monthsLeft) / s.months" style="background:#8a7bd6"></i></div></div>
                  <p class="muted small">{{ s.status === 'building' ? s.monthsLeft + ' of ' + s.months + ' months left · ' + money(s.cost / s.months) + '/month' : s.status === 'done' ? 'Complete' : 'Abandoned' }}</p>
                </div>
              } @empty { <p class="muted small">{{ m() ? 'No great works under way. Dream big: a cathedral, a canal, an order of knights, an alchemists\' tower.' : 'No grand schemes under way. Dream big: a moon base, a wonder weapon, a mega-canal, a national AI.' }}</p> }
              <div class="scheme-form">
                <input type="text" [placeholder]="m() ? 'e.g. The Great Cathedral of Lisbon' : 'e.g. Operation Starfall moon base'" [ngModel]="schemeName()" (ngModelChange)="schemeName.set($event)" />
                <div class="row">
                  <select [ngModel]="schemeKind()" (ngModelChange)="schemeKind.set($event)" title="What it gives you when it is finished">
                    @for (k of schemeKinds; track k.id) { <option [value]="k.id">{{ k.label }}</option> }
                  </select>
                  <select [ngModel]="schemeSize()" (ngModelChange)="schemeSize.set(+$event)" title="Total cost, billed monthly until complete">
                    @for (z of schemeSizes; track z.share) { <option [value]="z.share">{{ z.label }} · {{ money(n.gdp * z.share) }}</option> }
                  </select>
                  <button type="button" [disabled]="!schemeName().trim()" (click)="startScheme(n.gdp)">Begin</button>
                </div>
                <p class="muted small">Bigger schemes take longer and pay off more. Any wilder details can go in your written orders.</p>
              </div>

              @if (home(); as h) {
                <h3>{{ m() ? 'Your realm' : 'The home front' }}</h3>
                <div class="aim strife home" [class.danger]="h.s.stage === 'crisis' || h.s.stage === 'civil_war'">
                  <span><b>{{ h.s.stage === 'calm' ? (m() ? 'Quiet' : 'Calm') : stageLabel(h.s.stage) }}</b>{{ h.s.movement ? ' · ' + h.s.movement : '' }}{{ h.s.cause ? ' · over ' + h.s.cause : '' }}</span>
                  <div class="bar thin"><div><i [style.width.%]="h.s.level" [style.background]="h.s.level >= 75 ? '#c0504d' : '#c0804d'"></i></div></div>
                  <span class="muted small">Pressure {{ h.s.level | number: '1.0-0' }} / 100 · {{ m() ? 'loyalty of your captains' : 'loyalty of the military' }} {{ h.loyalty | number: '1.0-0' }}{{ h.loyalty < 45 ? ' (dangerously low)' : '' }}</span>
                  <span class="muted small">{{ homeHint(h.s.stage) }}</span>
                </div>
              }
              @if (worldAims().length) {
                <h3>{{ m() ? 'Designs of other realms' : 'What the world is plotting' }}</h3>
                @for (x of worldAims(); track x.code) {
                  <div class="aim" [class.threat]="x.aim.target === g.playerNation" (click)="store.selectNation(x.code); store.tab.set('diplomacy')">
                    <span><b>{{ x.name }}</b> · {{ x.aim.title }}</span>
                    <div class="bar thin"><div><i [style.width.%]="x.aim.progress" [style.background]="x.aim.target === g.playerNation ? '#c0504d' : '#6f8fb8'"></i></div></div>
                  </div>
                }
              }
              @if (turmoil().length) {
                <h3>{{ m() ? 'Realms in turmoil' : 'Countries in turmoil' }}</h3>
                @for (x of turmoil(); track x.code) {
                  <div class="aim strife" (click)="store.selectNation(x.code); store.tab.set('diplomacy')">
                    <span><b>{{ x.name }}</b> · {{ stageLabel(x.s.stage) }}{{ x.s.movement ? ' (' + x.s.movement + ')' : '' }}</span>
                    <div class="bar thin"><div><i [style.width.%]="x.s.level" style="background:#c0804d"></i></div></div>
                  </div>
                }
              }
              @if (n.demography; as d) {
                <p class="muted small">Migration last month: {{ d.netMigration >= 0 ? '+' : '' }}{{ d.netMigration * 1000 | number: '1.0-0' }}k
                  @if (d.refugees > 0.001) { \u00b7 hosting {{ d.refugees * 1000 | number: '1.0-0' }}k refugees }
                  @if (d.fled > 0.001) { \u00b7 {{ d.fled * 1000 | number: '1.0-0' }}k have fled abroad }</p>
              }

              <h3>Game</h3>
              <button type="button" class="tiny-btn" (click)="store.yearReview.set(g.year - (g.month === 1 ? 1 : 0))" [disabled]="!g.series?.length">Year in review</button>
              <label class="slider">Difficulty
                <select [value]="g.difficulty ?? 'normal'" (change)="store.setDifficulty($any($event.target).value)">
                  <option value="easy">Easy</option><option value="normal">Normal</option><option value="hard">Hard</option><option value="brutal">Brutal</option>
                </select>
              </label>
              <label class="slider">Realism
                <select [value]="g.realism ?? 'cinematic'" (change)="store.setRealism($any($event.target).value)">
                  <option value="grounded">Grounded</option><option value="cinematic">Cinematic</option><option value="unhinged">Anything goes</option>
                </select>
              </label>

              <h3>Construction</h3>
              @for (pr of myProjects(); track pr.id) {
                <div class="proj" (click)="store.selectProvince(pr.province)">
                  <span>{{ pr.label }} <em>{{ store.provinceName(pr.province) }}</em></span>
                  <div class="meter"><i [style.width.%]="(pr.progress / pr.months) * 100" [class.paused]="pr.paused"></i></div>
                  <b>{{ pr.paused ? 'paused' : (pr.months - pr.progress | number: '1.0-0') + ' mo' }}</b>
                </div>
              } @empty { <p class="muted small">{{ m() ? 'Nothing being built. Pick a province to raise castles, markets, workshops or a cathedral.' : 'Nothing under construction. Pick a province and build factories, mines, farms or infrastructure.' }}</p> }

              @if (charts().labels.length > 1) {
                <h3>History</h3>
                 <wl-line-chart [title]="m() ? 'Wealth (M ducats a year)' : 'GDP ($bn a year)'" [series]="charts().gdp" [labels]="charts().labels" [fmt]="moneyFmt" [zero]="false" />
                 <wl-line-chart [title]="m() ? 'Treasury and debt (M ducats)' : 'Treasury and debt ($bn)'" [series]="charts().money" [labels]="charts().labels" [fmt]="moneyFmt" [zero]="true" />
                <wl-line-chart title="Stability" [series]="charts().stability" [labels]="charts().labels" [fmt]="numFmt" />
              }

              @if (myWars().length) {
                <h3>Wars</h3>
                @for (w of myWars(); track w.id) {
                  <div class="war">
                    <strong>{{ w.name }}</strong>
                    <span>{{ names(w.attackers) }} vs {{ names(w.defenders) }}</span>
                    <div class="score"><i [style.left.%]="50 + (w.attackers.includes(g.playerNation) ? w.warScore : -w.warScore) / 2"></i></div>
                    <span class="small muted">War score {{ (w.attackers.includes(g.playerNation) ? w.warScore : -w.warScore) | number: '1.0-0' }}</span>
                  </div>
                }
              }
            }
          }

          <!-- ================= PROVINCE ================= -->
          @case ('province') {
            @if (province(); as p) {
              <div class="head"><span class="swatch" [style.background]="g.nations[p.owner]?.color ?? '#5b5144'"></span><h2>{{ p.name }}</h2></div>
              <p class="muted">
                {{ p.owner ? store.nationName(p.owner) : 'Unclaimed native land' }}{{ p.isCapital ? ' · capital' : '' }}
                @if (m() && p.religion) { · {{ p.religion }} }
                @if (m() && p.region) { · {{ regionName(p.region) }} }
                @if (p.controller !== p.owner) { · <span class="warn">occupied by {{ store.nationName(p.controller) }}</span> }
              </p>
              <div class="stats">
                <div><span>Population</span><strong>{{ pop(p.population) }}</strong></div>
                <div><span>Output</span><strong>{{ money(p.gdp) }}</strong><em>per year</em></div>
                <div><span>Development</span><strong>{{ p.development | number: '1.1-1' }}</strong><em>/ 10</em></div>
                <div><span>{{ m() ? 'Crafts' : 'Industry' }}</span><strong>{{ p.industry | number: '1.1-1' }}</strong><em>/ 10</em></div>
                @if (m() && (p.natives ?? 0) > 0.5) { <div><span>{{ p.nativePeople || 'Natives' }}</span><strong>{{ (p.natives ?? 0) | number: '1.0-0' }}k</strong><em>hostility {{ (p.nativeHostility ?? 0) | number: '1.0-0' }}</em></div> }
                <div><span>Terrain</span><strong class="cap">{{ p.terrain }}</strong></div>
                <div><span>Resource</span><strong class="cap">{{ p.resource.replace('_', ' ') }}</strong></div>
                <div><span>Fortification</span><strong>{{ p.fort }}</strong><em>/ 5</em></div>
                <div><span>Devastation</span><strong>{{ p.devastation | number: '1.0-0' }}</strong></div>
                @if (p.depot) { <div><span>Supply depot</span><strong>{{ p.depot }}</strong><em>/ 3</em></div> }
                @if (g.supplyMap?.[p.id]; as s) { <div><span>Your supply</span><strong>{{ s | number: '1.1-1' }}</strong><em>{{ s >= 4 ? 'full' : s >= 2 ? 'strained' : 'thin' }}</em></div> }
              </div>
              @if (outputs(p).length) {
                <p class="outputs">Produces: @for (o of outputs(p); track o.name) { <span>{{ o.icon }} {{ o.name }} {{ money(o.value) }}</span> }</p>
              }
              @if (p.siegeBy) {
                <p class="warn">🏰 Under siege by {{ store.nationName(p.siegeBy) }}: {{ p.siegeProgress }}/{{ p.fort }} months</p>
              }
              <div class="bar"><label>Unrest <b>{{ p.unrest | number: '1.0-0' }}</b></label><div><i [style.width.%]="p.unrest" [style.background]="barColor(100 - p.unrest)"></i></div></div>

              <wl-province-holdings [province]="p.id" />
              @if (projectsHere().length) {
                <h3>Under construction</h3>
                @for (pr of projectsHere(); track pr.id) {
                  <div class="proj"><span>{{ pr.label }} <em>{{ store.nationName(pr.nation) }}</em></span>
                    <div class="meter"><i [style.width.%]="(pr.progress / pr.months) * 100" [class.paused]="pr.paused"></i></div>
                    <b>{{ pr.paused ? 'paused' : (pr.months - pr.progress | number: '1.0-0') + ' mo' }}</b></div>
                }
              }
              @if (armiesHere().length) {
                <h3>Armies here</h3>
                @for (a of armiesHere(); track a.id) {
                  <div class="row"><span class="swatch" [style.background]="g.nations[a.owner].color"></span>{{ store.nationName(a.owner) }} {{ a.name }} <b>{{ troops(a.strength) }}</b></div>
                }
              }

              @if (m() && colonyHere(); as c) {
                <h3>Colony</h3>
                <p class="muted small">{{ c.name }} of {{ store.nationName(c.owner) }}: {{ c.settlers | number: '1.1-1' }}k settlers, {{ c.progress | number: '1.0-0' }}% grown.</p>
                @if (c.owner === g.playerNation) {
                  <div class="btns">
                    <button type="button" (click)="native(p.id, 'trade')">Trade with natives</button>
                    <button type="button" (click)="native(p.id, 'gifts')">Send gifts</button>
                    <button type="button" (click)="native(p.id, 'treaty')">Sign a treaty</button>
                    <button type="button" (click)="native(p.id, 'convert')">Send missionaries</button>
                    <button type="button" class="danger" (click)="native(p.id, 'drive_out')" title="Kill or drive out the natives: fast, bloody, and they will want revenge">Drive them out</button>
                    <button type="button" (click)="provinceCmd('abandon_colony', p.id)">Abandon</button>
                  </div>
                }
              } @else if (m() && !p.owner) {
                <h3>Colonize</h3>
                <div class="inline">
                  <input type="number" min="0.5" max="5" step="0.5" [ngModel]="settlers()" (ngModelChange)="settlers.set($event)" /> <span class="muted">thousand settlers</span>
                  <button type="button" (click)="colonize(p.id)">Found colony</button>
                </div>
                <p class="muted small">Needs a known region, ships for overseas land, and colonists ({{ store.player()?.realm?.colonists ?? 0 | number: '1.1-1' }}k ready).</p>
              }
              @if (m() && p.owner === g.playerNation && p.religion && p.religion !== store.player()?.realm?.religion) {
                <div class="btns"><button type="button" (click)="provinceCmd('convert_province', p.id)">Send missionaries ({{ p.religion }} → {{ store.player()?.realm?.religion }})</button></div>
              }
              @if (p.minority && !m()) {
                <h3>{{ p.minority }} movement</h3>
                <div class="bar"><label>Separatism <b>{{ p.separatism ?? 0 | number: '1.0-0' }}</b>{{ p.autonomy ? ' \u00b7 autonomous' : '' }}</label><div><i [style.width.%]="p.separatism ?? 0" [style.background]="barColor(100 - (p.separatism ?? 0))"></i></div></div>
                @if (p.owner === g.playerNation) {
                  <div class="btns">
                    @if (!p.autonomy) { <button type="button" (click)="provinceCmd('grant_autonomy', p.id)">Grant autonomy</button> }
                    <button type="button" (click)="provinceCmd('crackdown', p.id)">Crack down</button>
                    <button type="button" (click)="referendum(p.id)">Hold referendum</button>
                  </div>
                }
              }
              @if (!m() && store.atWar(g.playerNation, p.controller)) {
                <h3>Strike</h3>
                <div class="btns">
                  @for (t of strikeTargets; track t.id) { <button type="button" (click)="strike(p.id, t.id, false)" [title]="'Air strike on ' + t.label">\u2708 {{ t.label }}</button> }
                </div>
                <div class="btns">
                  @for (t of strikeTargets; track t.id) { <button type="button" (click)="strike(p.id, t.id, true)" [title]="'Two missile salvos at ' + t.label">\u{1F680} {{ t.label }}</button> }
                </div>
                @if ((store.player()?.air?.warheads ?? 0) > 0) {
                  <button type="button" class="danger" (click)="nuke(p.id)">\u2622 Nuclear strike</button>
                }
              }
              @if (p.owner === g.playerNation) {
                <h3>Invest</h3>
                <div class="inline">
                  <input type="number" min="0.1" step="0.5" [ngModel]="investAmount()" (ngModelChange)="investAmount.set($event)" /> <span class="muted">{{ m() ? 'M ducats' : 'USD bn' }}</span>
                </div>
                <div class="btns">
                  <button type="button" (click)="invest(p.id, 'development')">Development</button>
                  <button type="button" (click)="invest(p.id, 'industry')">{{ m() ? 'Workshops' : 'Industry' }}</button>
                  <button type="button" (click)="invest(p.id, 'fort')">{{ m() ? 'Castle walls' : 'Fort' }} ({{ money(1.5 * scale() * (p.fort + 1)) }})</button>
                  @if ((p.depot ?? 0) < 3) { <button type="button" (click)="invest(p.id, 'depot')" title="Extends army supply range from here">{{ m() ? 'Granary' : 'Depot' }} ({{ money(2 * scale() * ((p.depot ?? 0) + 1)) }})</button> }
                  @if (p.coastal && (p.shipyard ?? 0) < 3) { <button type="button" (click)="invest(p.id, 'shipyard')">Shipyard ({{ money(4 * scale() * ((p.shipyard ?? 0) + 1)) }})</button> }
                  @if (m()) { <button type="button" (click)="invest(p.id, 'cathedral')" title="The clergy and your prestige rise">Cathedral</button> }
                  @if (!m() && (p.airbase ?? 0) < 3) { <button type="button" (click)="invest(p.id, 'airbase')">Airbase ({{ money(3 * ((p.airbase ?? 0) + 1)) }})</button> }
                </div>
                <div class="inline build">
                  <select [value]="buildKind()" (change)="buildKind.set($any($event.target).value)">
                    @for (k of buildKinds(); track k.id + k.good) { <option [value]="k.id + (k.good ? ' ' + k.good : '')" [title]="k.help">{{ k.name }} ({{ k.months }} mo)</option> }
                  </select>
                  <button type="button" (click)="invest(p.id, buildKind())">Build</button>
                </div>
                <p class="muted small">{{ buildHelp() }}</p>
                @if (p.controller === p.owner) {
                  <h3>Recruit</h3>
                  <div class="inline">
                    <input type="number" min="1" step="5" [ngModel]="recruitAmount()" (ngModelChange)="recruitAmount.set($event)" /> <span class="muted">thousand</span>
                    @if (m()) {
                      <select [value]="unitType()" (change)="unitType.set($any($event.target).value)">
                        @for (u of store.catalogue()?.units ?? []; track u) { <option [value]="u">{{ u.replace('_', ' ') }}</option> }
                      </select>
                    }
                    <button type="button" (click)="recruit(p.id)">Raise</button>
                  </div>
                }
              } @else if (p.controller === g.playerNation) {
                <h3>Occupied by you</h3>
                <div class="btns">
                  @if ((p.depot ?? 0) < 3) { <button type="button" (click)="invest(p.id, 'depot')" title="Extends army supply range from here">Build supply depot ({{ money(2 * ((p.depot ?? 0) + 1)) }})</button> }
                </div>
              } @else {
                <h3>Orders</h3>
                <div class="btns">
                  <button type="button" (click)="store.selectNation(p.owner); store.tab.set('diplomacy')">Diplomacy with {{ store.nationName(p.owner) }}</button>
                  @if (p.owner) { <button type="button" (click)="store.addOrder('Covertly support stability operations in ' + p.name + ' (' + store.nationName(p.owner) + ').')">{{ m() ? 'Bribe the local lords' : 'Covert operation' }}</button> }
                </div>
              }
            } @else {
              <p class="muted">Click a province on the map.</p>
            }
          }

          <!-- ================= DIPLOMACY ================= -->
          @case ('diplomacy') {
            @if (focusNation(); as f) {
              <div class="head"><wl-flag [svg]="f.flag" style="--flag-w: 36px" /><h2>{{ f.name }}</h2></div>
              <button type="button" class="tiny-link" (click)="store.tab.set('government')">See {{ f.name }}'s leaders ›</button>
              <p class="muted">{{ gov(f.government) }}{{ f.leader ? ' · ' + f.leader : '' }}</p>
              @if (f.code !== g.playerNation) {
                <div class="stats">
                  <div><span>{{ m() ? 'Wealth' : 'GDP' }}</span><strong>{{ money(f.gdp) }}</strong></div>
                  <div><span>Stability</span><strong>{{ f.stability | number: '1.0-0' }}</strong></div>
                  <div><span>Forces</span><strong>{{ troops(strengthOf(f.code)) }}</strong></div>
                  <div><span>Opinion of you</span><strong [class.neg]="store.opinion(g.playerNation, f.code) < 0">{{ store.opinion(g.playerNation, f.code) }}</strong></div>
                </div>
                <p class="chips">
                  @if (store.atWar(g.playerNation, f.code)) { <span class="chip war">At war</span> }
                  @for (t of store.treatiesBetween(g.playerNation, f.code); track t.type + t.a) { <span class="chip">{{ t.type.replace('_', ' ') }}</span> }
                </p>
                @if (f.goals) { <p class="goals">{{ f.goals }}</p> }
                @if (f.ambition; as a) {
                  <div class="aim" [class.threat]="a.target === g.playerNation">
                    <span><b>{{ a.status === 'active' ? 'Current aim' : a.status === 'achieved' ? 'Achieved' : 'Failed' }}:</b> {{ a.title }}</span>
                    @if (a.status === 'active') { <div class="bar thin"><div><i [style.width.%]="a.progress" [style.background]="a.target === g.playerNation ? '#c0504d' : '#6f8fb8'"></i></div></div> }
                    @if (a.note) { <p class="muted small">{{ a.note }}</p> }
                    @if (f.agenda?.length) { <p class="muted small">Then: {{ agendaText(f.agenda!) }}</p> }
                  </div>
                }
                @if (f.strife && f.strife.stage !== 'calm') {
                  <div class="aim strife">
                    <span><b>{{ stageLabel(f.strife.stage) }}</b>{{ f.strife.movement ? ' · ' + f.strife.movement : '' }}{{ f.strife.cause ? ' · over ' + f.strife.cause : '' }}</span>
                    <div class="bar thin"><div><i [style.width.%]="f.strife.level" style="background:#c0804d"></i></div></div>
                  </div>
                }
                @if (m() && f.realm; as fr) {
                  <p class="muted small">{{ fr.religion }} · house {{ fr.dynasty || '—' }} · legitimacy {{ fr.legitimacy | number: '1.0-0' }}{{ fr.liege ? ' · vassal of ' + store.nationName(fr.liege) + ' (fealty ' + (fr.fealty | number: '1.0-0') + ')' : '' }}{{ fr.regency ? ' · regency' : '' }}{{ fr.excommunicated ? ' · excommunicated' : '' }}</p>
                }
                @if ((store.player()?.air?.warheads ?? 0) > 0) {
                  <button type="button" class="danger tiny-btn" (click)="threaten(f.code)" title="Nuclear coercion: may force concessions; always costs goodwill">\u2622 Nuclear threat</button>
                }
                <button type="button" class="talk-btn" (click)="store.talkTo({ nation: f.code })">&#128172; Open talks with {{ f.name }}</button>
                <h3>Propose</h3>
                <div class="btns">
                  @for (o of m() ? medievalOffers : offers; track o.label) {
                    <button type="button" (click)="store.addOrder(o.text(f.name))">{{ o.label }}</button>
                  }
                </div>
                <p class="muted small">Proposals are added to your written orders. The AI decides how {{ f.name }} responds.</p>
              }
              @if (!m()) { <wl-pressure-panel [code]="f.code" /> }
            }
            @if (!m()) { <wl-world-bodies /> }
            <h3>Nations</h3>
            <input class="search" type="search" placeholder="Filter…" [ngModel]="filter()" (ngModelChange)="filter.set($event)" />
            <ul class="nations">
              @for (n of nationList(); track n.code) {
                <li [class.on]="n.code === store.selectedNation()" (click)="store.selectNation(n.code)">
                  <wl-flag [svg]="n.flag" style="--flag-w: 20px" />
                  <span class="name">{{ n.name }}</span>
                  @if (store.atWar(g.playerNation, n.code)) { <span class="chip war">war</span> }
                  @else if (store.allied(g.playerNation, n.code)) { <span class="chip ally">ally</span> }
                  <span class="op" [class.neg]="store.opinion(g.playerNation, n.code) < 0">{{ store.opinion(g.playerNation, n.code) }}</span>
                </li>
              }
            </ul>
          }

          <!-- ================= MILITARY ================= -->
          @case ('military') {
            <nav class="subnav">
              @for (s of m() ? militarySubs.slice(0, 3) : militarySubs; track s.id) { <button type="button" [class.on]="store.militarySub() === s.id" (click)="store.militarySub.set(s.id)">{{ s.label }}</button> }
            </nav>
            @switch (store.militarySub()) {
              @case ('command') { <wl-order-of-battle /> }
              @case ('navy') { <wl-navy-panel /> }
              @case ('air') { <wl-airforce-panel /> }
              @case ('nuclear') { <wl-air-panel /> }
              @default {
            <h2>Armed forces</h2>
            <p class="muted small">Tick armies and press <b>Plan operation</b> to preview routes, timing and odds before you commit, or use <b>Move</b> for a quick march.
              Armies move two provinces a month; fortified enemy provinces must be besieged.</p>
            <div class="op-bar">
              <span>{{ store.planArmies().length }} selected</span>
              <button type="button" class="primary" [disabled]="!store.planArmies().length" (click)="store.startPlanning()">Plan operation</button>
              @if (store.planArmies().length) { <button type="button" (click)="store.cancelPlan()">Clear</button> }
            </div>
            @for (a of store.myArmies(); track a.id) {
              <div class="army" [class.on]="store.selectedArmy() === a.id" [class.picked]="store.planArmies().includes(a.id)">
                <div class="army-head">
                  <label class="pick"><input type="checkbox" [checked]="store.planArmies().includes(a.id)" (change)="store.togglePlanArmy(a.id)" />
                    <strong>{{ a.name }}</strong></label><span>{{ troops(a.strength) }}</span>
                </div>
                <div class="small muted">At {{ store.provinceName(a.province) }}{{ a.target ? ' → ' + store.provinceName(a.target) : '' }} · morale {{ a.morale | percent }}</div>
                <div class="btns">
                  <button type="button" (click)="store.inspectedArmy.set(a.id)">Details</button>
                  <button type="button" (click)="store.selectedArmy.set(store.selectedArmy() === a.id ? null : a.id)">{{ store.selectedArmy() === a.id ? 'Cancel' : 'Move' }}</button>
                  @if (a.target) { <button type="button" (click)="store.command({ type: 'move_army', army: a.id, province: a.province })">Halt</button> }
                  <button type="button" class="danger" (click)="disband(a.id, a.name)">Disband</button>
                </div>
              </div>
            } @empty {
              <p class="muted">You have no armies. Recruit from a province you control.</p>
            }
            <wl-forces-panel />
            @if (g.wars.length) {
              <h3>World conflicts</h3>
              @for (w of g.wars; track w.id) {
                <div class="war"><strong>{{ w.name }}</strong><span>{{ names(w.attackers) }} vs {{ names(w.defenders) }}</span></div>
              }
            }
              }
            }
          }

          <!-- ================= CHRONICLE ================= -->
          @case ('trade') { <wl-trade-panel /> }
          @case ('policy') { <wl-policy-panel /> }
          @case ('navy') { <wl-navy-panel /> }
          @case ('command') { <wl-command-panel /> }
          @case ('research') { <wl-research-panel /> }
          @case ('intel') { <wl-intel-panel /> }
          @case ('chronicle') {
            <h2>Chronicle</h2>
            @for (r of history(); track r.turn) {
              <details class="entry">
                <summary><span class="date">{{ r.date }}</span> {{ r.headline }}</summary>
                <p class="narr">{{ r.narrative }}</p>
                @for (e of r.events; track $index) { <p class="ev"><b>{{ e.title }}.</b> {{ e.description }}</p> }
                @for (b of r.battleRecords ?? []; track b.id) {
                  <button type="button" class="battle-btn" (click)="store.openBattle.set(b)">⚔ Battle of {{ store.provinceName(b.province) }} · map</button>
                }
                @if (r.battles.length) { <ul class="small">@for (b of r.battles; track $index) { <li>{{ b }}</li> }</ul> }
              </details>
            } @empty {
              <p class="muted">History has not been written yet. End your first turn.</p>
            }
          }
        }
      }
    </div>
  `,
  styles: `
    .subnav { display: flex; gap: 3px; margin-bottom: 10px; background: #151d2a; padding: 3px; border-radius: 8px; } .subnav button { flex: 1; font-size: 12px; padding: 5px 4px !important; background: none !important; border: none !important; color: #a89f8a !important; } .subnav .on { background: #39404f !important; color: #fff !important; }
    .danger { border-color: #a04048 !important; color: #ffb0a8 !important; margin-top: 4px; } .tiny-btn { font-size: 11.5px; padding: 3px 10px !important; margin: 4px 0; }
    .proj { display: grid; grid-template-columns: 1fr 70px 52px; gap: 6px; align-items: center; font-size: 12px; margin: 3px 0; cursor: pointer; }
    .proj em { color: #968e7b; font-style: normal; } .proj b { text-align: right; font-weight: 500; color: #ddd3bd; font-size: 11px; }
    .proj .meter { height: 6px; background: #1c2533; border-radius: 3px; overflow: hidden; } .proj .meter i { display: block; height: 100%; background: #f2c14e; } .proj .meter i.paused { background: #766f5f; }
    .build { margin-top: 6px; } .build select { flex: 1; min-width: 0; }
    .outputs { font-size: 12px; color: #ddd3bd; display: flex; flex-wrap: wrap; gap: 4px 10px; margin: 6px 0; } .outputs span { white-space: nowrap; }
    .talk-btn { width: 100%; margin: 6px 0 2px; }
    :host { display: flex; flex-direction: column; min-height: 0; min-width: 0; overflow: hidden; background: #10161f; border-left: 1px solid #2a3342; }
    .groups { display: grid; grid-template-columns: repeat(5, 1fr); gap: 2px; padding: 6px 6px 0; background: linear-gradient(180deg, #121925, #0f151e); border-bottom: 1px solid var(--brass-lo); }
    .grp { position: relative; display: flex !important; flex-direction: column; align-items: center; gap: 3px; background: none !important; border: none !important; border-radius: 6px 6px 0 0 !important;
      color: var(--muted) !important; padding: 7px 2px 6px !important; font: 600 10.5px var(--sans); letter-spacing: 0.08em; text-transform: uppercase; box-shadow: none !important; }
    .grp:hover { color: var(--parchment) !important; }
    .grp.on { color: var(--brass-hi) !important; background: linear-gradient(180deg, rgba(201,163,91,0.16), rgba(201,163,91,0.03)) !important; }
    .grp.on::after { content: ''; position: absolute; left: 18%; right: 18%; bottom: -1px; height: 2px; background: var(--brass-hi); box-shadow: 0 0 8px rgba(230,199,121,0.6); }
    .grp .badge { position: absolute; top: 3px; right: 14%; min-width: 16px; height: 16px; border-radius: 8px; background: var(--wax); color: #fbe3d6; font: 700 10px/16px var(--sans); text-align: center; padding: 0 4px; }
    .subnav { padding: 6px 10px 0; border-bottom: 1px solid var(--line); background: #10161f; }
    .blurb { margin: 0 0 5px; font: italic 12px var(--serif); color: var(--muted); }
    .subtabs { display: flex; gap: 2px; flex-wrap: wrap; }
    .subtabs button { background: none !important; border: none !important; border-bottom: 2px solid transparent !important; border-radius: 0 !important; color: var(--muted) !important;
      padding: 5px 9px !important; font-size: 12.5px; box-shadow: none !important; }
    .subtabs button.on { color: var(--parchment) !important; border-bottom-color: var(--brass) !important; }
    .tabs { display: none; }
    .tabs button { flex: 1 0 auto; background: none !important; border: none !important; border-bottom: 2px solid transparent !important; border-radius: 0 !important; color: #a89f8a; padding: 8px 7px !important; font-size: 12.5px; cursor: pointer; }
    .tabs button.on { color: #f4e7c5; border-bottom-color: #c9a35b !important; }
    .body { padding: 16px; overflow-y: auto; flex: 1; }
    .head { display: flex; align-items: center; gap: 10px; }
    h2 { margin: 0; font-family: Georgia, serif; font-size: 21px; }
    h3 { font-size: 12px; text-transform: uppercase; letter-spacing: 0.12em; color: #a89f8a; margin: 18px 0 8px; }
    .muted { color: #a89f8a; margin: 4px 0 10px; font-size: 14px; }
    .small { font-size: 12px; }
    .warn { color: #ffb36b; }
    .neg { color: #ff8a7a !important; }
    .cap { text-transform: capitalize; }
    .swatch { width: 14px; height: 14px; border-radius: 3px; display: inline-block; flex: none; }
    .stats { display: grid; grid-template-columns: 1fr 1fr; gap: 8px; margin: 10px 0; }
    .stats div { background: #151d2a; border-radius: 8px; padding: 8px 10px; display: flex; flex-direction: column; }
    .stats span { font-size: 11px; color: #a89f8a; text-transform: uppercase; letter-spacing: 0.06em; }
    .stats strong { font-size: 17px; font-variant-numeric: tabular-nums; }
    .stats em { font-size: 11px; color: #8fc79a; font-style: normal; }
    .bar { margin: 8px 0; }
    .bar label { font-size: 12px; color: #a89f8a; display: flex; justify-content: space-between; }
    .bar div { height: 6px; background: #1c2533; border-radius: 3px; overflow: hidden; margin-top: 3px; }
    .bar i { display: block; height: 100%; }
    .budget { width: 100%; font-size: 13px; border-collapse: collapse; font-variant-numeric: tabular-nums; }
    .budget td { padding: 3px 0; } .budget td:last-child { text-align: right; }
    .budget .total td { border-top: 1px solid #2a3342; font-weight: 700; padding-top: 6px; }
    .slider { display: flex; flex-direction: column; font-size: 13px; gap: 4px; margin-bottom: 10px; }
    .slider input { width: 100%; }
    .goals { font-style: italic; color: #ddd3bd; font-size: 14px; margin: 0; }
    .scheme { margin: 6px 0; }
    .row-line { display: flex; justify-content: space-between; font-size: 13px; margin-top: 4px; }
    .scheme-head { display: flex; gap: 8px; align-items: baseline; }
    .scheme-head em { color: #9aa6bb; font-size: 12px; font-style: normal; }
    .scheme-head .tiny-link { margin-left: auto; }
    .scheme-form { display: grid; gap: 6px; margin-top: 6px; }
    .scheme-form .row { display: flex; gap: 6px; }
    .scheme-form .row select { flex: 1; min-width: 0; }
    .bar.thin > div { height: 5px; }
    .aim { padding: 5px 6px; margin: 4px 0; border-left: 3px solid #6f8fb8; background: rgba(255,255,255,0.03); cursor: pointer; font-size: 13px; }
    .aim.threat { border-left-color: #c0504d; }
    .aim.strife { border-left-color: #c0804d; }
    .aim.home { cursor: default; display: flex; flex-direction: column; gap: 3px; } .aim.home.danger { border-left-color: #c0504d; background: rgba(192,80,77,0.08); }
    .aim p { margin: 2px 0 0; }
    .war { background: #241a24; border: 1px solid #5a2e38; border-radius: 8px; padding: 8px 10px; margin-bottom: 8px; display: flex; flex-direction: column; gap: 3px; font-size: 13px; }
    .score { position: relative; height: 6px; background: linear-gradient(90deg, #c8453b, #555 50%, #3fa66b); border-radius: 3px; margin: 4px 0; }
    .score i { position: absolute; top: -3px; width: 4px; height: 12px; background: #fff; border-radius: 2px; transform: translateX(-2px); }
    .row { display: flex; gap: 8px; align-items: center; font-size: 13px; margin-bottom: 4px; } .row b { margin-left: auto; }
    .inline { display: flex; gap: 8px; align-items: center; margin-bottom: 8px; } .inline input { width: 90px; }
    .btns { display: flex; flex-wrap: wrap; gap: 6px; }
    .btns button { font-size: 12px; padding: 6px 10px; }
    .chips { display: flex; flex-wrap: wrap; gap: 4px; margin: 6px 0; }
    .chip { font-size: 11px; padding: 2px 7px; border-radius: 10px; background: #2a3342; text-transform: capitalize; }
    .chip.war { background: #7a2630; } .chip.ally { background: #275c3f; }
    .search { width: 100%; margin-bottom: 6px; }
    .nations { list-style: none; padding: 0; margin: 0; }
    .nations li { display: flex; align-items: center; gap: 8px; padding: 6px 8px; border-radius: 6px; cursor: pointer; font-size: 13px; }
    .nations li:hover, .nations li.on { background: #19212e; }
    .nations .name { flex: 1; } .nations .op { font-variant-numeric: tabular-nums; color: #8fc79a; width: 32px; text-align: right; }
    .army { background: #151d2a; border: 1px solid #2a3342; border-radius: 8px; padding: 10px; margin-bottom: 8px; }
    .army.on { border-color: #ffe08a; }
    .tiny-link { background: none !important; border: none !important; color: #e0c27a !important; padding: 0 !important; font-size: 12px; margin-bottom: 6px; }
    .army.picked { border-color: #c9a35b; background: #221f17; }
    .pick { display: flex; gap: 6px; align-items: center; cursor: pointer; }
    .op-bar { display: flex; align-items: center; gap: 8px; margin: 6px 0 10px; font-size: 13px; color: #a89f8a; }
    .op-bar span { margin-right: auto; }
    .army-head { display: flex; justify-content: space-between; margin-bottom: 2px; }
    .army .btns { margin-top: 8px; }
    .danger:hover { border-color: #a04048 !important; color: #ff8a8a; }
    .entry { border-bottom: 1px solid #2a3342; padding: 8px 0; }
    .battle-btn { font-size: 12px; padding: 3px 8px !important; margin: 2px 4px 2px 0; }
    .entry summary { cursor: pointer; font-size: 14px; } .date { color: #c9a35b; font-size: 12px; margin-right: 6px; }
    .narr { white-space: pre-line; font-size: 13px; color: #ddd3bd; } .ev { font-size: 13px; margin: 4px 0; }
  `,
})
export class SidePanelComponent {
  /** feudal_monarchy → Feudal monarchy */
  gov(s: string | null | undefined): string { const t = (s ?? '').replace(/_/g, ' '); return t.charAt(0).toUpperCase() + t.slice(1); }
  readonly store = inject(GameStore);
  private readonly _cat = this.store.loadCatalogue();
  readonly tabs: { id: Tab; label: string }[] = [
    { id: 'advisor', label: 'Adviser' }, { id: 'rivals', label: 'Rivals' }, { id: 'economy', label: 'Money' }, { id: 'opinion', label: 'Polls' }, { id: 'warfare', label: 'War effort' }, { id: 'nation', label: 'Nation' }, { id: 'government', label: 'People' }, { id: 'province', label: 'Province' }, { id: 'diplomacy', label: 'Diplomacy' },
    { id: 'trade', label: 'Trade' }, { id: 'policy', label: 'Policy' }, { id: 'research', label: 'Research' }, { id: 'command', label: 'High Command' }, { id: 'military', label: 'Military' }, { id: 'intel', label: 'Intel' }, { id: 'chronicle', label: 'Chronicle' },
  ];
  readonly m = this.store.medieval;
  /** Five sections, each a handful of tabs, so the panel reads as: what is happening, my state, the world, war, this place. */
  readonly groups = computed(() => {
    const g = this.store.game();
    const tab = (id: Tab) => this.visibleTabs().find(t => t.id === id);
    const modernOnly: Tab[] = ['economy', 'opinion', 'warfare'];
    const pick = (...ids: Tab[]) => ids.filter(id => !this.m() || !modernOnly.includes(id)).map(tab).filter((t): t is { id: Tab; label: string } => !!t);
    const rivals = (g?.rivals ?? []).filter(r => r.status === 'active' && (r.kind === 'nemesis' || r.kind === 'betrayer')).length;
    const decisions = (g?.choices ?? []).filter(c => !c.resolved).length;
    return [
      { id: 'briefing', label: 'Briefing', icon: 'briefing', badge: decisions || 0, blurb: 'What is happening, what your adviser recommends, and who has it in for you.', tabs: pick('advisor', 'chronicle', 'rivals') },
      { id: 'state', label: this.m() ? 'Realm' : 'Nation', icon: 'state', badge: 0, blurb: 'Run the country: budget and taxes, ministers and institutions, laws and research.', tabs: pick('nation', 'economy', 'opinion', 'government', 'policy', 'research') },
      { id: 'world', label: 'World', icon: 'world', badge: rivals, blurb: 'Other countries: relations and treaties, trade, and what your spies can see.', tabs: pick('diplomacy', 'trade', 'intel') },
      { id: 'war', label: 'War', icon: 'war', badge: 0, blurb: 'Your armies, fleets and air force, and the commanders who lead them.', tabs: pick('military', 'warfare', 'command') },
      { id: 'place', label: 'Province', icon: 'province', badge: 0, blurb: 'The province selected on the map: its people, wealth, buildings and forces.', tabs: pick('province') },
    ].map(gr => ({ ...gr, tabs: gr.tabs.length ? gr.tabs : [{ id: 'advisor' as Tab, label: 'Adviser' }] }));
  });
  readonly group = computed(() => this.groups().find(gr => gr.tabs.some(t => t.id === this.store.tab())) ?? this.groups()[0]);
  readonly visibleTabs = computed(() => this.m() ? this.tabs.filter(t => t.id !== 'command').map(t => t.id === 'nation' ? { ...t, label: 'Realm' } : t.id === 'government' ? { ...t, label: 'Court' } : t) : this.tabs);
  readonly scale = computed(() => (this.m() ? 0.02 : 1));
  readonly settlers = signal(1);
  readonly unitType = signal('levy');
  readonly colonyHere = computed(() => {
    const g = this.store.game(), id = this.store.selectedProvince();
    return g && id ? (g.colonies ?? []).find(c => c.province === id) ?? null : null;
  });
  regionName(id: string) { return this.store.catalogue()?.regions?.find(r => r.id === id)?.name ?? id; }
  native(province: string, text: string) {
    if (text === 'drive_out' && !confirm('Send soldiers to drive out the natives? Thousands will die and the survivors will seek revenge.')) return;
    void this.store.command({ type: 'native_relations', province, text });
  }
  colonize(province: string) { void this.store.command({ type: 'found_colony', province, amount: this.settlers() }); }
  readonly medievalOffers = [
    { label: 'Alliance', text: (n: string) => `Propose an alliance with ${n}.` },
    { label: 'Royal marriage', text: (n: string) => `Arrange a royal marriage between our house and the ruling house of ${n}.` },
    { label: 'Trade privileges', text: (n: string) => `Negotiate trade privileges for our merchants in ${n}.` },
    { label: 'Demand fealty', text: (n: string) => `Demand that ${n} swear fealty to our crown as a vassal.` },
    { label: 'Demand tribute', text: (n: string) => `Demand yearly tribute from ${n}.` },
    { label: 'Press claim', text: (n: string) => `Press our dynasty's claim to the throne of ${n}.` },
    { label: 'Send envoys', text: (n: string) => `Send envoys with gifts to improve relations with ${n}.` },
    { label: 'Peace', text: (n: string) => `Seek peace with ${n}.` },
    { label: 'Declare war', text: (n: string) => `Declare war on ${n}. Casus belli: ` },
  ];
  readonly offers = [
    { label: 'Alliance', text: (n: string) => `Propose a defensive alliance with ${n}.` },
    { label: 'Trade deal', text: (n: string) => `Negotiate a trade agreement with ${n}.` },
    { label: 'Non-aggression', text: (n: string) => `Offer ${n} a non-aggression pact.` },
    { label: 'Military access', text: (n: string) => `Request military access through ${n}.` },
    { label: 'Improve relations', text: (n: string) => `Send a diplomatic mission to improve relations with ${n}.` },
    { label: 'Sanctions', text: (n: string) => `Impose economic sanctions on ${n}.` },
    { label: 'Peace', text: (n: string) => `Seek a negotiated peace with ${n}.` },
    { label: 'Declare war', text: (n: string) => `Declare war on ${n}. War goal: ` },
  ];

  readonly schemeName = signal('');
  readonly schemeKind = signal('prestige');
  readonly schemeSize = signal(0.08);
  readonly schemeKinds = [
    { id: 'prestige', label: 'Prestige: the world admires you' }, { id: 'economy', label: 'Economy: lasting growth' },
    { id: 'stability', label: 'Stability: unrest fades' }, { id: 'research', label: 'Research: a leap ahead' },
    { id: 'military', label: 'Military: stronger forces' }, { id: 'dread', label: 'Dread: the world fears you' },
  ];
  readonly schemeSizes = [{ share: 0.04, label: 'Modest' }, { share: 0.08, label: 'Grand' }, { share: 0.2, label: 'Colossal' }, { share: 0.5, label: 'Insane' }];
  kindLabel(k: string) { return this.schemeKinds.find(x => x.id === k)?.label.split(':')[0] ?? k; }
  readonly myLoans = computed(() => {
    const g = this.store.game();
    return (g?.loans ?? []).filter(l => l.lender === g?.playerNation || l.borrower === g?.playerNation);
  });
  readonly myEffects = computed(() => {
    const g = this.store.game();
    if (!g) return [];
    const me = g.playerNation;
    return (g.modifiers ?? []).filter(x => x.nation === me || (x.from === me && x.stat === 'treasury')).map(x => {
      const pays = x.from === me && x.nation !== me;
      const amt = pays ? -x.amount : x.amount;
      const label = x.stat === 'treasury' ? `${amt >= 0 ? '+' : '-'}${fmtMoney(Math.abs(amt))}/mo`
        : x.stat === 'debt' ? `debt ${amt >= 0 ? '+' : '-'}${fmtMoney(Math.abs(amt))}/mo`
        : `${x.stat.replace('_', ' ')} ${amt >= 0 ? '+' : ''}${+amt.toFixed(2)}${['economy', 'population'].includes(x.stat) ? '%' : ''}/mo`;
      const good = ['debt', 'unrest', 'devastation', 'tariff'].includes(x.stat) ? -amt : amt;
      return { reason: pays ? `${x.reason} (you pay)` : x.reason, stat: x.stat, monthsLeft: x.monthsLeft, label, sign: Math.sign(good) };
    });
  });
  readonly mySchemes = computed(() => {
    const g = this.store.game();
    return (g?.schemes ?? []).filter(s => s.owner === g?.playerNation && (s.status === 'building' || g.turn - s.endTurn <= 3));
  });
  readonly home = computed(() => {
    const g = this.store.game();
    const n = g?.nations[g.playerNation];
    if (!g || !n?.strife) return null;
    const brass = (g.characters ?? []).filter(c => c.nation === n.code && c.alive && c.active && ['chief_of_staff', 'defence', 'general', 'intelligence', 'admiral'].includes(c.role));
    const loyalty = brass.length ? brass.reduce((a, c) => a + c.loyalty, 0) / brass.length : 60;
    return { s: n.strife, loyalty };
  });
  homeHint(stage: string) {
    const m = this.m();
    return ({
      calm: m ? 'The realm is at peace with its ruler.' : 'No organised opposition. Recessions, war and repression raise the pressure.',
      unrest: m ? 'Grumbling. Good harvests and victories will quiet it.' : 'Grumbling. Past 55 an organised movement forms.',
      movement: m ? 'Sworn leagues gather. Past 75 the realm turns against you.' : 'An organised opposition. Past 75 the country is in crisis, and the generals start to talk.',
      crisis: m ? 'Every month risks a plot or a rising. Pay, reform or crush.' : 'Every month risks a coup or civil war. Concede, purge, or ride it out.',
      civil_war: m ? 'Rebels hold part of your realm. Win the war.' : 'Rebels hold part of the country. Win the war.',
    } as Record<string, string>)[stage] ?? '';
  }
  readonly turmoil = computed(() => {
    const g = this.store.game();
    if (!g) return [];
    return Object.values(g.nations).filter(n => n.alive && n.code !== g.playerNation && n.strife && n.strife.stage !== 'calm' && n.strife.stage !== 'unrest')
      .map(n => ({ code: n.code, name: n.name, s: n.strife! })).sort((a, b) => b.s.level - a.s.level).slice(0, 8);
  });
  stageLabel(s: string) {
    return ({ unrest: 'Discontent', movement: 'Opposition movement', crisis: 'Crisis', civil_war: 'Civil war' } as Record<string, string>)[s] ?? s;
  }
  agendaText(a: string[]) {
    const words: Record<string, string> = { conquer: 'conquest', alliance: 'allies', prosperity: 'prosperity', arms: 'rearmament', wonder: 'a great work', subvert: 'subversion' };
    return a.map(k => words[k] ?? k).join(', then ');
  }
  readonly worldAims = computed(() => {
    const g = this.store.game();
    if (!g) return [];
    const all = Object.values(g.nations).filter(n => n.alive && n.code !== g.playerNation && n.ambition?.status === 'active')
      .map(n => ({ code: n.code, name: n.name, gdp: n.gdp, aim: n.ambition! }));
    const mine = all.filter(x => x.aim.target === g.playerNation);
    const big = all.filter(x => x.aim.target !== g.playerNation).sort((a, b) => b.gdp - a.gdp).slice(0, 8);
    return [...mine, ...big];
  });
  startScheme(gdp: number) {
    const name = this.schemeName().trim();
    if (!name) return;
    void this.store.command({ type: 'start_scheme', text: name, target: this.schemeKind(), amount: +(gdp * this.schemeSize()).toFixed(6), province: '' });
    this.schemeName.set('');
  }
  cancelScheme(name: string) { void this.store.command({ type: 'cancel_scheme', text: name }); }
  readonly tax = signal(0.25);
  readonly spend = signal(0.2);
  readonly investAmount = signal(5);
  readonly militarySubs: { id: 'army' | 'command' | 'navy' | 'air' | 'nuclear'; label: string }[] = [{ id: 'army', label: 'Army' }, { id: 'command', label: 'Command tree' }, { id: 'navy', label: 'Navy' }, { id: 'air', label: 'Air force' }, { id: 'nuclear', label: 'Missiles & nuclear' }];
  readonly strikeTargets = [{ id: 'industry', label: 'Industry' }, { id: 'army', label: 'Army' }, { id: 'depot', label: 'Depots' }, { id: 'infrastructure', label: 'Infrastructure' }];
  provinceCmd(type: string, province: string) { void this.store.command({ type, province }); }
  referendum(province: string) { if (confirm('Hold an independence referendum? The region may vote to leave.')) this.provinceCmd('referendum', province); }
  strike(province: string, text: string, missile: boolean) { void this.store.command({ type: missile ? 'missile_strike' : 'air_strike', province, text, amount: missile ? 2 : 0 }); }
  nuke(province: string) {
    if (!confirm('Use a nuclear weapon? Hundreds of thousands will die, the world will turn against you, and any nuclear-armed enemy or ally will retaliate.')) return;
    if (!confirm('Final confirmation: launch?')) return;
    void this.store.command({ type: 'nuclear_strike', province });
  }
  threaten(target: string) { if (confirm('Threaten them with nuclear weapons? Every nation will think less of you.')) void this.store.command({ type: 'nuclear_threat', target }); }
  readonly buildKind = signal('factory goods');
  readonly buildKinds = computed(() => (this.store.catalogue()?.construction ?? []).filter(k => k.good));
  readonly buildHelp = computed(() => this.buildKinds().find(k => (k.id + (k.good ? ' ' + k.good : '')) === this.buildKind())?.help ?? '');
  readonly myProjects = computed(() => (this.store.game()?.projects ?? []).filter(p => p.nation === this.store.game()?.playerNation && p.kind !== 'ship'));
  readonly projectsHere = computed(() => (this.store.game()?.projects ?? []).filter(p => p.province === this.store.selectedProvince()));
  readonly moneyFmt = (v: number) => fmtMoney(v);
  readonly numFmt = (v: number) => (v == null ? '\u2014' : v.toFixed(0));
  readonly charts = computed(() => {
    const s = this.store.game()?.series ?? [];
    const labels = s.map(x => x.date);
    return {
      labels,
      gdp: [{ name: 'GDP', color: '#338ced', values: s.map(x => x.gdp) }],
      money: [{ name: 'Treasury', color: '#0aac23', values: s.map(x => x.treasury) }, { name: 'Debt', color: '#e76624', values: s.map(x => x.debt) }],
      stability: [{ name: 'Stability', color: '#9887ef', values: s.map(x => x.stability) }],
    };
  });
  outputs(p: { capacity?: Record<string, number> | null }) {
    const cap = p.capacity ?? {};
    return GOODS.filter(gd => (cap[gd.id] ?? 0) >= 0.05).map(gd => ({ name: gd.name, icon: gd.icon, value: cap[gd.id] }))
      .sort((a, b) => b.value - a.value).slice(0, 4);
  }
  readonly recruitAmount = signal(20);
  readonly filter = signal('');

  money = fmtMoney; pop = fmtPop; troops = fmtTroops;

  constructor() {
    // Keep sliders in step with the server state whenever the player's nation changes.
    effect(() => this.syncSliders());
  }

  readonly province = computed(() => {
    const g = this.store.game(), id = this.store.selectedProvince();
    return g && id ? g.provinces[id] : null;
  });
  readonly armiesHere = computed(() => {
    const g = this.store.game(), id = this.store.selectedProvince();
    return g && id ? g.armies.filter(a => a.province === id) : [];
  });
  readonly armySize = computed(() => this.store.myArmies().reduce((s, a) => s + a.strength, 0));
  readonly focusNation = computed<Nation | null>(() => {
    const g = this.store.game(), c = this.store.selectedNation();
    return g && c ? g.nations[c] ?? null : null;
  });
  readonly myWars = computed(() => {
    const g = this.store.game();
    return g ? g.wars.filter(w => w.attackers.includes(g.playerNation) || w.defenders.includes(g.playerNation)) : [];
  });
  readonly history = computed(() => [...(this.store.game()?.history ?? [])].reverse());
  readonly nationList = computed(() => {
    const g = this.store.game();
    if (!g) return [];
    const q = this.filter().toLowerCase();
    const me = g.playerNation;
    return Object.values(g.nations)
      .filter(n => n.alive && n.code !== me && (!q || n.name.toLowerCase().includes(q)))
      .sort((a, b) => Math.abs(this.store.opinion(me, b.code)) * 50 + b.gdp - (Math.abs(this.store.opinion(me, a.code)) * 50 + a.gdp))
      .slice(0, 80);
  });

  syncSliders() {
    const n = this.store.player();
    if (n) { this.tax.set(n.taxRate); this.spend.set(n.civilSpending); }
  }

  strengthOf(code: string) { return (this.store.game()?.armies ?? []).filter(a => a.owner === code).reduce((s, a) => s + a.strength, 0); }
  names(codes: string[]) { return codes.map(c => this.store.nationName(c)).join(', '); }
  barColor(v: number) { return v > 60 ? '#3fa66b' : v > 35 ? '#c9a35b' : '#c8453b'; }

  setTax() { void this.store.command({ type: 'set_tax', amount: +this.tax() }); }
  setSpend() { void this.store.command({ type: 'set_spending', amount: +this.spend() }); }
  invest(province: string, kind: string) { void this.store.command({ type: 'invest', province, amount: +this.investAmount(), text: kind }); }
  recruit(province: string) { void this.store.command({ type: 'recruit', province, amount: +this.recruitAmount(), ...(this.m() ? { text: this.unitType() } : {}) }); }
  disband(army: string, name: string) {
    if (confirm(`Disband the ${name}? Its troops return to the manpower pool.`)) void this.store.command({ type: 'disband', army });
  }
}
