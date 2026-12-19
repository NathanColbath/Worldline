import { TradePanelComponent } from './trade-panel.component';
import { PolicyPanelComponent } from './policy-panel.component';
import { NavyPanelComponent } from './navy-panel.component';
import { ResearchPanelComponent } from './research-panel.component';
import { IntelPanelComponent } from './intel-panel.component';
import { WorldBodiesComponent } from './world-bodies.component';
import { AirPanelComponent } from './air-panel.component';
import { AirForcePanelComponent } from './airforce-panel.component';
import { CommandPanelComponent } from './command-panel.component';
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

@Component({
  selector: 'wl-side-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, DecimalPipe, PercentPipe, AdvisorPanelComponent, GovernmentPanelComponent, FlagComponent, TradePanelComponent, PolicyPanelComponent, NavyPanelComponent, LineChartComponent, ResearchPanelComponent, IntelPanelComponent, WorldBodiesComponent, AirPanelComponent, AirForcePanelComponent, CommandPanelComponent],
  template: `
    <nav class="tabs">
      @for (t of tabs; track t.id) {
        <button type="button" [class.on]="store.tab() === t.id" (click)="store.tab.set(t.id)">{{ t.label }}</button>
      }
    </nav>
    <div class="body">
      @if (store.game(); as g) {
        @switch (store.tab()) {

          @case ('advisor') { <wl-advisor-panel /> }
          @case ('government') { <wl-government-panel [code]="store.selectedNation()" /> }

          <!-- ================= NATION ================= -->
          @case ('nation') {
            @if (store.player(); as n) {
              <div class="head"><wl-flag [svg]="n.flag" style="--flag-w: 36px" /><h2>{{ n.name }}</h2></div>
              <p class="muted">{{ n.government }}{{ n.leader ? ' · ' + n.leader : '' }}</p>
              <div class="stats">
                <div><span>GDP</span><strong>{{ money(n.gdp) }}</strong><em [class.neg]="n.annualGrowth < 0">{{ n.annualGrowth >= 0 ? '+' : '' }}{{ n.annualGrowth | number: '1.1-1' }}%/yr</em></div>
                <div><span>Population</span><strong>{{ pop(n.population) }}</strong></div>
                <div><span>Treasury</span><strong>{{ money(n.treasury) }}</strong></div>
                <div><span>Debt</span><strong>{{ money(n.debt) }}</strong><em>{{ n.debt / n.gdp | percent }} of GDP</em></div>
                <div><span>Armed forces</span><strong>{{ troops(armySize()) }}</strong><em>quality {{ n.militaryQuality | number: '1.2-2' }}</em></div>
                <div><span>Manpower</span><strong>{{ troops(n.manpower) }}</strong><em>of {{ troops(n.manpowerCap) }}</em></div>
              </div>
              <div class="bar"><label>Stability <b>{{ n.stability | number: '1.0-0' }}</b></label><div><i [style.width.%]="n.stability" [style.background]="barColor(n.stability)"></i></div></div>
              <div class="bar"><label>War support <b>{{ n.warSupport | number: '1.0-0' }}</b></label><div><i [style.width.%]="n.warSupport" style="background:#b78b4a"></i></div></div>

              <h3>Monthly budget</h3>
              <table class="budget">
                <tr><td>Tax revenue</td><td>{{ money(n.lastBudget.revenue) }}</td></tr>
                <tr><td>Trade income</td><td>{{ money(n.lastBudget.trade) }}</td></tr>
                <tr><td>Civil spending</td><td class="neg">{{ money(-n.lastBudget.civil) }}</td></tr>
                <tr><td>Military upkeep</td><td class="neg">{{ money(-n.lastBudget.military) }}</td></tr>
                <tr><td>Debt interest</td><td class="neg">{{ money(-n.lastBudget.interest) }}</td></tr>
                <tr><td>Investment</td><td class="neg">{{ money(-n.lastBudget.investment) }}</td></tr>
                @if (n.lastBudget.policies) { <tr><td>Policies</td><td class="neg">{{ money(-n.lastBudget.policies) }}</td></tr> }
                @if (n.lastBudget.research) { <tr><td title="Research spending above the 1% of GDP inside civil spending">Research (above 1%)</td><td [class.neg]="n.lastBudget.research > 0">{{ money(-n.lastBudget.research) }}</td></tr> }
                <tr class="total"><td>Balance</td><td [class.neg]="n.lastBudget.net < 0">{{ money(n.lastBudget.net) }}</td></tr>
              </table>

              <h3>Policy</h3>
              <label class="slider">Taxes {{ tax() | percent: '1.0-0' }} of GDP
                <input type="range" min="0.05" max="0.6" step="0.01" [ngModel]="tax()" (ngModelChange)="tax.set($event)" (change)="setTax()" />
              </label>
              <label class="slider">Civil spending {{ spend() | percent: '1.0-0' }} of GDP
                <input type="range" min="0.05" max="0.5" step="0.01" [ngModel]="spend()" (ngModelChange)="spend.set($event)" (change)="setSpend()" />
              </label>
              <p class="muted small">Higher taxes fill the treasury but cost stability and growth. Spending buys stability.</p>

              @if (n.goals) { <h3>National goals</h3><p class="goals">{{ n.goals }}</p> }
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

              <h3>Construction</h3>
              @for (pr of myProjects(); track pr.id) {
                <div class="proj" (click)="store.selectProvince(pr.province)">
                  <span>{{ pr.label }} <em>{{ store.provinceName(pr.province) }}</em></span>
                  <div class="meter"><i [style.width.%]="(pr.progress / pr.months) * 100" [class.paused]="pr.paused"></i></div>
                  <b>{{ pr.paused ? 'paused' : (pr.months - pr.progress | number: '1.0-0') + ' mo' }}</b>
                </div>
              } @empty { <p class="muted small">Nothing under construction. Pick a province and build factories, mines, farms or infrastructure.</p> }

              @if (charts().labels.length > 1) {
                <h3>History</h3>
                <wl-line-chart title="GDP ($bn a year)" [series]="charts().gdp" [labels]="charts().labels" [fmt]="moneyFmt" [zero]="false" />
                <wl-line-chart title="Treasury and debt ($bn)" [series]="charts().money" [labels]="charts().labels" [fmt]="moneyFmt" [zero]="true" />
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
              <div class="head"><span class="swatch" [style.background]="g.nations[p.owner].color"></span><h2>{{ p.name }}</h2></div>
              <p class="muted">
                {{ store.nationName(p.owner) }}{{ p.isCapital ? ' · capital' : '' }}
                @if (p.controller !== p.owner) { · <span class="warn">occupied by {{ store.nationName(p.controller) }}</span> }
              </p>
              <div class="stats">
                <div><span>Population</span><strong>{{ pop(p.population) }}</strong></div>
                <div><span>Output</span><strong>{{ money(p.gdp) }}</strong><em>per year</em></div>
                <div><span>Development</span><strong>{{ p.development | number: '1.1-1' }}</strong><em>/ 10</em></div>
                <div><span>Industry</span><strong>{{ p.industry | number: '1.1-1' }}</strong><em>/ 10</em></div>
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

              @if (p.minority) {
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
              @if (store.atWar(g.playerNation, p.controller)) {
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
                  <input type="number" min="0.1" step="0.5" [ngModel]="investAmount()" (ngModelChange)="investAmount.set($event)" /> <span class="muted">USD bn</span>
                </div>
                <div class="btns">
                  <button type="button" (click)="invest(p.id, 'development')">Development</button>
                  <button type="button" (click)="invest(p.id, 'industry')">Industry</button>
                  <button type="button" (click)="invest(p.id, 'fort')">Fort ({{ money(1.5 * (p.fort + 1)) }})</button>
                  @if ((p.depot ?? 0) < 3) { <button type="button" (click)="invest(p.id, 'depot')" title="Extends army supply range from here">Depot ({{ money(2 * ((p.depot ?? 0) + 1)) }})</button> }
                  @if (p.coastal && (p.shipyard ?? 0) < 3) { <button type="button" (click)="invest(p.id, 'shipyard')">Shipyard ({{ money(4 * ((p.shipyard ?? 0) + 1)) }})</button> }
                  @if ((p.airbase ?? 0) < 3) { <button type="button" (click)="invest(p.id, 'airbase')">Airbase ({{ money(3 * ((p.airbase ?? 0) + 1)) }})</button> }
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
                    <input type="number" min="1" step="5" [ngModel]="recruitAmount()" (ngModelChange)="recruitAmount.set($event)" /> <span class="muted">thousand troops</span>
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
                  <button type="button" (click)="store.addOrder('Covertly support stability operations in ' + p.name + ' (' + store.nationName(p.owner) + ').')">Covert operation</button>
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
              <p class="muted">{{ f.government }}{{ f.leader ? ' · ' + f.leader : '' }}</p>
              @if (f.code !== g.playerNation) {
                <div class="stats">
                  <div><span>GDP</span><strong>{{ money(f.gdp) }}</strong></div>
                  <div><span>Stability</span><strong>{{ f.stability | number: '1.0-0' }}</strong></div>
                  <div><span>Forces</span><strong>{{ troops(strengthOf(f.code)) }}</strong></div>
                  <div><span>Opinion of you</span><strong [class.neg]="store.opinion(g.playerNation, f.code) < 0">{{ store.opinion(g.playerNation, f.code) }}</strong></div>
                </div>
                <p class="chips">
                  @if (store.atWar(g.playerNation, f.code)) { <span class="chip war">At war</span> }
                  @for (t of store.treatiesBetween(g.playerNation, f.code); track t.type + t.a) { <span class="chip">{{ t.type.replace('_', ' ') }}</span> }
                </p>
                @if (f.goals) { <p class="goals">{{ f.goals }}</p> }
                @if ((store.player()?.air?.warheads ?? 0) > 0) {
                  <button type="button" class="danger tiny-btn" (click)="threaten(f.code)" title="Nuclear coercion: may force concessions; always costs goodwill">\u2622 Nuclear threat</button>
                }
                <button type="button" class="talk-btn" (click)="store.talkTo({ nation: f.code })">&#128172; Open talks with {{ f.name }}</button>
                <h3>Propose</h3>
                <div class="btns">
                  @for (o of offers; track o.label) {
                    <button type="button" (click)="store.addOrder(o.text(f.name))">{{ o.label }}</button>
                  }
                </div>
                <p class="muted small">Proposals are added to your written orders. The AI decides how {{ f.name }} responds.</p>
              }
            }
            <wl-world-bodies />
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
              @for (s of militarySubs; track s.id) { <button type="button" [class.on]="store.militarySub() === s.id" (click)="store.militarySub.set(s.id)">{{ s.label }}</button> }
            </nav>
            @switch (store.militarySub()) {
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
    .subnav { display: flex; gap: 3px; margin-bottom: 10px; background: #16213a; padding: 3px; border-radius: 8px; } .subnav button { flex: 1; font-size: 12px; padding: 5px 4px !important; background: none !important; border: none !important; color: #9aa6bd !important; } .subnav .on { background: #2c3d5e !important; color: #fff !important; }
    .danger { border-color: #a04048 !important; color: #ffb0a8 !important; margin-top: 4px; } .tiny-btn { font-size: 11.5px; padding: 3px 10px !important; margin: 4px 0; }
    .proj { display: grid; grid-template-columns: 1fr 70px 52px; gap: 6px; align-items: center; font-size: 12px; margin: 3px 0; cursor: pointer; }
    .proj em { color: #8994a9; font-style: normal; } .proj b { text-align: right; font-weight: 500; color: #cfd6e4; font-size: 11px; }
    .proj .meter { height: 6px; background: #1d2a44; border-radius: 3px; overflow: hidden; } .proj .meter i { display: block; height: 100%; background: #f2c14e; } .proj .meter i.paused { background: #6f7a90; }
    .build { margin-top: 6px; } .build select { flex: 1; min-width: 0; }
    .outputs { font-size: 12px; color: #cfd6e4; display: flex; flex-wrap: wrap; gap: 4px 10px; margin: 6px 0; } .outputs span { white-space: nowrap; }
    .talk-btn { width: 100%; margin: 6px 0 2px; }
    :host { display: flex; flex-direction: column; min-height: 0; min-width: 0; overflow: hidden; background: #111a2b; border-left: 1px solid #26344f; }
    .tabs { display: flex; flex-wrap: wrap; border-bottom: 1px solid #26344f; }
    .tabs button { flex: 1 0 auto; background: none !important; border: none !important; border-bottom: 2px solid transparent !important; border-radius: 0 !important; color: #9aa6bd; padding: 8px 7px !important; font-size: 12.5px; cursor: pointer; }
    .tabs button.on { color: #f4e7c5; border-bottom-color: #d9b45b !important; }
    .body { padding: 16px; overflow-y: auto; flex: 1; }
    .head { display: flex; align-items: center; gap: 10px; }
    h2 { margin: 0; font-family: Georgia, serif; font-size: 21px; }
    h3 { font-size: 12px; text-transform: uppercase; letter-spacing: 0.12em; color: #9aa6bd; margin: 18px 0 8px; }
    .muted { color: #9aa6bd; margin: 4px 0 10px; font-size: 14px; }
    .small { font-size: 12px; }
    .warn { color: #ffb36b; }
    .neg { color: #ff8a7a !important; }
    .cap { text-transform: capitalize; }
    .swatch { width: 14px; height: 14px; border-radius: 3px; display: inline-block; flex: none; }
    .stats { display: grid; grid-template-columns: 1fr 1fr; gap: 8px; margin: 10px 0; }
    .stats div { background: #16213a; border-radius: 8px; padding: 8px 10px; display: flex; flex-direction: column; }
    .stats span { font-size: 11px; color: #9aa6bd; text-transform: uppercase; letter-spacing: 0.06em; }
    .stats strong { font-size: 17px; font-variant-numeric: tabular-nums; }
    .stats em { font-size: 11px; color: #8fc79a; font-style: normal; }
    .bar { margin: 8px 0; }
    .bar label { font-size: 12px; color: #9aa6bd; display: flex; justify-content: space-between; }
    .bar div { height: 6px; background: #1d2a44; border-radius: 3px; overflow: hidden; margin-top: 3px; }
    .bar i { display: block; height: 100%; }
    .budget { width: 100%; font-size: 13px; border-collapse: collapse; font-variant-numeric: tabular-nums; }
    .budget td { padding: 3px 0; } .budget td:last-child { text-align: right; }
    .budget .total td { border-top: 1px solid #26344f; font-weight: 700; padding-top: 6px; }
    .slider { display: flex; flex-direction: column; font-size: 13px; gap: 4px; margin-bottom: 10px; }
    .slider input { width: 100%; }
    .goals { font-style: italic; color: #cfd6e4; font-size: 14px; margin: 0; }
    .war { background: #241a24; border: 1px solid #5a2e38; border-radius: 8px; padding: 8px 10px; margin-bottom: 8px; display: flex; flex-direction: column; gap: 3px; font-size: 13px; }
    .score { position: relative; height: 6px; background: linear-gradient(90deg, #c8453b, #555 50%, #3fa66b); border-radius: 3px; margin: 4px 0; }
    .score i { position: absolute; top: -3px; width: 4px; height: 12px; background: #fff; border-radius: 2px; transform: translateX(-2px); }
    .row { display: flex; gap: 8px; align-items: center; font-size: 13px; margin-bottom: 4px; } .row b { margin-left: auto; }
    .inline { display: flex; gap: 8px; align-items: center; margin-bottom: 8px; } .inline input { width: 90px; }
    .btns { display: flex; flex-wrap: wrap; gap: 6px; }
    .btns button { font-size: 12px; padding: 6px 10px; }
    .chips { display: flex; flex-wrap: wrap; gap: 4px; margin: 6px 0; }
    .chip { font-size: 11px; padding: 2px 7px; border-radius: 10px; background: #26344f; text-transform: capitalize; }
    .chip.war { background: #7a2630; } .chip.ally { background: #275c3f; }
    .search { width: 100%; margin-bottom: 6px; }
    .nations { list-style: none; padding: 0; margin: 0; }
    .nations li { display: flex; align-items: center; gap: 8px; padding: 6px 8px; border-radius: 6px; cursor: pointer; font-size: 13px; }
    .nations li:hover, .nations li.on { background: #1b263b; }
    .nations .name { flex: 1; } .nations .op { font-variant-numeric: tabular-nums; color: #8fc79a; width: 32px; text-align: right; }
    .army { background: #16213a; border: 1px solid #26344f; border-radius: 8px; padding: 10px; margin-bottom: 8px; }
    .army.on { border-color: #ffe08a; }
    .tiny-link { background: none !important; border: none !important; color: #8fb6ff !important; padding: 0 !important; font-size: 12px; margin-bottom: 6px; }
    .army.picked { border-color: #d9b45b; background: #221f17; }
    .pick { display: flex; gap: 6px; align-items: center; cursor: pointer; }
    .op-bar { display: flex; align-items: center; gap: 8px; margin: 6px 0 10px; font-size: 13px; color: #9aa6bd; }
    .op-bar span { margin-right: auto; }
    .army-head { display: flex; justify-content: space-between; margin-bottom: 2px; }
    .army .btns { margin-top: 8px; }
    .danger:hover { border-color: #a04048 !important; color: #ff8a8a; }
    .entry { border-bottom: 1px solid #26344f; padding: 8px 0; }
    .battle-btn { font-size: 12px; padding: 3px 8px !important; margin: 2px 4px 2px 0; }
    .entry summary { cursor: pointer; font-size: 14px; } .date { color: #d9b45b; font-size: 12px; margin-right: 6px; }
    .narr { white-space: pre-line; font-size: 13px; color: #cfd6e4; } .ev { font-size: 13px; margin: 4px 0; }
  `,
})
export class SidePanelComponent {
  readonly store = inject(GameStore);
  private readonly _cat = this.store.loadCatalogue();
  readonly tabs: { id: Tab; label: string }[] = [
    { id: 'advisor', label: 'Advisor' }, { id: 'nation', label: 'Nation' }, { id: 'government', label: 'People' }, { id: 'province', label: 'Province' }, { id: 'diplomacy', label: 'Diplomacy' },
    { id: 'trade', label: 'Trade' }, { id: 'policy', label: 'Policy' }, { id: 'research', label: 'Research' }, { id: 'command', label: 'High Command' }, { id: 'military', label: 'Military' }, { id: 'intel', label: 'Intel' }, { id: 'chronicle', label: 'Chronicle' },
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

  readonly tax = signal(0.25);
  readonly spend = signal(0.2);
  readonly investAmount = signal(5);
  readonly militarySubs: { id: 'army' | 'navy' | 'air' | 'nuclear'; label: string }[] = [{ id: 'army', label: 'Army' }, { id: 'navy', label: 'Navy' }, { id: 'air', label: 'Air force' }, { id: 'nuclear', label: 'Missiles & nuclear' }];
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
  barColor(v: number) { return v > 60 ? '#3fa66b' : v > 35 ? '#d9b45b' : '#c8453b'; }

  setTax() { void this.store.command({ type: 'set_tax', amount: +this.tax() }); }
  setSpend() { void this.store.command({ type: 'set_spending', amount: +this.spend() }); }
  invest(province: string, kind: string) { void this.store.command({ type: 'invest', province, amount: +this.investAmount(), text: kind }); }
  recruit(province: string) { void this.store.command({ type: 'recruit', province, amount: +this.recruitAmount() }); }
  disband(army: string, name: string) {
    if (confirm(`Disband the ${name}? Its troops return to the manpower pool.`)) void this.store.command({ type: 'disband', army });
  }
}
