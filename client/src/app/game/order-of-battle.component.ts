import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { GameStore, fmtTroops } from '../game.store';
import { Army, ArmyGroup, Character, Formation } from '../models';
import { PersonComponent } from './government-panel.component';

const LAND = ['', 'Colonel', 'Brigadier General', 'Major General', 'Lieutenant General', 'General', 'Field Marshal'];
const NAVAL = ['', 'Captain', 'Commodore', 'Rear Admiral', 'Vice Admiral', 'Admiral', 'Fleet Admiral'];
const MEDIEVAL = ['', 'Knight', 'Knight Banneret', 'Captain', 'Marshal', 'Lord Marshal', 'Constable'];
const ARMY_RANK = 4, GROUP_RANK = 5;

type Sel =
  | { kind: 'staff'; person: string }
  | { kind: 'group'; group: string }
  | { kind: 'army'; army: string }
  | { kind: 'formation'; army: string; formation: string };

/** The chain of command as a tree: high command, army groups, armies, formations, each with its commander and rank. */
@Component({
  selector: 'wl-order-of-battle',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [PersonComponent],
  template: `
    <h2>Chain of command</h2>
    <p class="muted small">Click a unit to see and change its commander. Drag an army onto an army group, or a formation onto another army in the same place.
      Seniority: a brigade needs a {{ rankName(1) }}, a division a {{ rankName(2) }}, an army a {{ rankName(4) }}, an army group a {{ rankName(5) }}.</p>

    <ul class="tree">
      <li>
        <div class="node top"><span class="ic">&#9733;</span><b>High command</b></div>
        <ul>
          @for (c of staff(); track c.id) {
            <li><div class="node" [class.sel]="isSel('staff', c.id)" (click)="sel.set({ kind: 'staff', person: c.id })">
              <span class="ic">&#9679;</span><span class="what">{{ c.title }}</span><span class="who">{{ rankOf(c) }} {{ c.name }}</span>
            </div></li>
          }
        </ul>
      </li>
      @for (gr of tree(); track gr.id) {
        <li>
          <div class="node grp" [class.sel]="isSel('group', gr.id)" [class.drop]="dropOn() === gr.id"
               (click)="gr.id !== '' && sel.set({ kind: 'group', group: gr.id })"
               (dragover)="onDragOver($event, gr.id)" (dragleave)="dropOn.set(null)" (drop)="dropArmy($event, gr.id)">
            <button type="button" class="tw" (click)="$event.stopPropagation(); toggle('g' + gr.id)">{{ closed().has('g' + gr.id) ? '&#9656;' : '&#9662;' }}</button>
            <span class="what">{{ gr.name }}</span>
            <span class="who" [class.vac]="gr.id !== '' && !gr.commander">{{ gr.id === '' ? 'answer to the high command' : gr.commander ? rankOf(gr.commander) + ' ' + gr.commander.name : 'vacant' }}</span>
            <span class="n">{{ troops(gr.strength) }}</span>
          </div>
          @if (!closed().has('g' + gr.id)) {
            <ul>
              @for (a of gr.armies; track a.id) {
                <li>
                  <div class="node army" draggable="true" (dragstart)="dragArmy($event, a.id)" [class.sel]="isSel('army', a.id)" [class.drop]="dropOn() === a.id"
                       (click)="sel.set({ kind: 'army', army: a.id })" (dragover)="onDragOverArmy($event, a)" (dragleave)="dropOn.set(null)" (drop)="dropFormation($event, a)">
                    <button type="button" class="tw" (click)="$event.stopPropagation(); toggle('a' + a.id)">{{ closed().has('a' + a.id) ? '&#9656;' : '&#9662;' }}</button>
                    <span class="what">{{ a.name }}</span>
                    <span class="who" [class.vac]="!commander(a.commanderId)">{{ commander(a.commanderId) ? rankOf(commander(a.commanderId)!) + ' ' + commander(a.commanderId)!.name : 'no commander' }}</span>
                    <span class="n">{{ troops(a.strength) }}</span>
                  </div>
                  @if (!closed().has('a' + a.id)) {
                    <ul>
                      @for (f of a.formations; track f.name) {
                        <li><div class="node frm" draggable="true" (dragstart)="dragFormation($event, a.id, f.name)" [class.sel]="isSel('formation', a.id, f.name)"
                                 (click)="sel.set({ kind: 'formation', army: a.id, formation: f.name })">
                          <span class="ic" [style.color]="typeColor(f.type)">&#9632;</span>
                          <span class="what">{{ f.name }}</span>
                          <span class="who" [class.vac]="!commander(f.commanderId)">{{ commander(f.commanderId) ? rankOf(commander(f.commanderId)!) + ' ' + commander(f.commanderId)!.name : '' }}</span>
                          <span class="n">{{ troops(f.share * a.strength) }}</span>
                        </div></li>
                      }
                    </ul>
                  }
                </li>
              } @empty { <li class="muted small empty">Drop armies here.</li> }
            </ul>
          }
        </li>
      }
    </ul>

    <div class="newgrp">
      <input type="text" [placeholder]="medieval() ? 'New battle, e.g. Vanguard' : 'New army group, e.g. Eastern Front'" [value]="groupName()" (input)="groupName.set($any($event.target).value)" />
      <button type="button" class="tiny" (click)="formGroup()">Form {{ medieval() ? 'battle' : 'army group' }}</button>
    </div>

    @if (selected(); as s) {
      <section class="editor">
        <h3>{{ s.label }}</h3>
        @if (s.person; as p) {
          <wl-person [c]="p" />
          <p class="rank">Rank: <b>{{ rankOf(p) }}</b>@if (s.need) { · post needs {{ rankName(s.need, p) }}+ }</p>
          <div class="btns">
            <button type="button" class="tiny" [disabled]="(p.rank ?? 0) >= 6" (click)="promote(p, 'up')">&#9650; Promote to {{ rankName((p.rank ?? 0) + 1, p) }}</button>
            <button type="button" class="tiny" [disabled]="(p.rank ?? 0) <= 1" (click)="promote(p, 'down')">&#9660; Demote</button>
          </div>
        } @else if (s.kind !== 'staff') { <p class="muted small">No one holds this command.</p> }

        @if (s.kind !== 'staff') {
          <div class="row">
            <select [value]="pick()" (change)="pick.set($any($event.target).value)">
              <option value="">Give command to…</option>
              @for (c of candidates(); track c.id) {
                <option [value]="c.id" [disabled]="(c.rank ?? 0) < s.need">{{ rankOf(c) }} {{ c.name }} · skill {{ c.skill }} · {{ postOf(c) }}{{ (c.rank ?? 0) < s.need ? ' (too junior)' : '' }}</option>
              }
            </select>
            <button type="button" class="tiny" [disabled]="!pick()" (click)="assign()">Assign</button>
          </div>
        }
        @if (s.kind === 'group') {
          <div class="row">
            <input type="text" placeholder="Rename" [value]="rename()" (input)="rename.set($any($event.target).value)" />
            <button type="button" class="tiny" [disabled]="!rename().trim()" (click)="renameGroup()">Rename</button>
            <button type="button" class="tiny" (click)="disband()">Disband</button>
          </div>
        }
        @if (s.kind === 'army' && s.army; as a) {
          <div class="row">
            <select [value]="a.groupId ?? ''" (change)="setGroup(a.id, $any($event.target).value)">
              <option value="">Answer to the high command</option>
              @for (g of groups(); track g.id) { <option [value]="g.id">{{ g.name }}</option> }
            </select>
          </div>
          <button type="button" class="tiny" (click)="store.inspectedArmy.set(a.id)">Open army card</button>
        }
        @if (s.kind === 'formation' && s.army; as a) {
          @if (neighbours(a).length) {
            <div class="row">
              <select [value]="moveTo()" (change)="moveTo.set($any($event.target).value)">
                <option value="">Move to another army here…</option>
                @for (o of neighbours(a); track o.id) { <option [value]="o.id">{{ o.name }}</option> }
              </select>
              <button type="button" class="tiny" [disabled]="!moveTo()" (click)="transfer(a.id, s.formation!)">Move</button>
            </div>
          }
        }
      </section>
    }
  `,
  styles: `
    h2 { margin: 0 0 4px; font-family: Georgia, serif; font-size: 19px; }
    h3 { font-size: 12px; text-transform: uppercase; letter-spacing: 0.12em; color: #a89f8a; margin: 0 0 8px; }
    .muted { color: #847c6a; } .small { font-size: 12px; }
    .tree, .tree ul { list-style: none; margin: 0; padding: 0; }
    .tree ul { margin-left: 13px; padding-left: 9px; border-left: 1px solid #333c4b; }
    .tree { margin: 10px 0; }
    .node { display: flex; align-items: center; gap: 6px; padding: 4px 6px; border-radius: 6px; cursor: pointer; font-size: 12px; min-width: 0; }
    .node:hover { background: #1b2741; } .node.sel { background: #39404f; outline: 1px solid #c9a35b; }
    .node.drop { background: #33452a; outline: 1px dashed #8fd16b; }
    .node.top { cursor: default; font-size: 13px; color: #f4e7c5; } .node.grp .what { font-weight: 700; color: #f4e7c5; }
    .node.army .what { font-weight: 600; } .node[draggable=true] { cursor: grab; }
    .what { flex: none; max-width: 45%; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .who { flex: 1; min-width: 0; color: #c4baa4; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .who.vac { color: #c8453b; font-style: italic; }
    .n { flex: none; color: #c9a35b; font-variant-numeric: tabular-nums; }
    .ic { flex: none; width: 12px; text-align: center; color: #a89f8a; }
    .tw { flex: none; width: 16px; padding: 0 !important; background: none !important; border: none !important; color: #a89f8a !important; font-size: 11px; }
    .empty { padding: 3px 6px; }
    .newgrp, .row { display: flex; gap: 6px; margin-top: 6px; } .newgrp input, .row select, .row input { flex: 1; min-width: 0; }
    .editor { margin-top: 12px; padding: 10px; border-radius: 8px; background: #121b30; border: 1px solid #333c4b; }
    .rank { font-size: 12px; color: #ddd3bd; margin: 6px 0; }
    .btns { display: flex; gap: 6px; flex-wrap: wrap; }
    .tiny { font-size: 11px; padding: 3px 9px !important; }
  `,
})
export class OrderOfBattleComponent {
  readonly store = inject(GameStore);
  readonly medieval = this.store.medieval;
  readonly sel = signal<Sel | null>(null);
  readonly closed = signal(new Set<string>());
  readonly dropOn = signal<string | null>(null);
  readonly groupName = signal('');
  readonly pick = signal('');
  readonly rename = signal('');
  readonly moveTo = signal('');
  private drag: { kind: 'army'; army: string } | { kind: 'formation'; army: string; formation: string } | null = null;

  troops(k: number) { return fmtTroops(k); }
  private me() { return this.store.game()?.playerNation ?? ''; }
  readonly groups = computed<ArmyGroup[]>(() => (this.store.game()?.armyGroups ?? []).filter(g => g.owner === this.me()));
  readonly staff = computed(() => this.store.cast(this.me()).filter(c => c.role === 'chief_of_staff' || c.role === 'admiral'));
  /** Armies under my command, grouped; my armies lent abroad are not in my chain of command. */
  readonly tree = computed(() => {
    const armies = this.store.myArmies();
    const sum = (l: Army[]) => l.reduce((s, a) => s + a.strength, 0);
    const out = this.groups().map(g => {
      const list = armies.filter(a => a.groupId === g.id);
      return { id: g.id, name: g.name, commander: this.commander(g.commanderId), armies: list, strength: sum(list) };
    });
    const free = armies.filter(a => !a.groupId || !this.groups().some(g => g.id === a.groupId));
    out.push({ id: '', name: 'Independent armies', commander: null, armies: free, strength: sum(free) });
    return out;
  });

  commander(id: string | null | undefined) { return this.store.character(id ?? null); }
  rankName(r: number, c?: Character) {
    const list = this.medieval() ? MEDIEVAL : c?.role === 'admiral' ? NAVAL : LAND;
    return list[Math.max(0, Math.min(6, r))] || '';
  }
  rankOf(c: Character) { return this.rankName(c.rank ?? 0, c); }
  typeColor(t: string) {
    return ({ infantry: '#9bb07a', mechanized: '#7aa4b0', armour: '#b07a6a', artillery: '#c9a35a', airborne: '#9a86c4', marines: '#5f8fc9', air: '#ddd3bd' } as Record<string, string>)[t] ?? '#a89f8a';
  }
  isSel(kind: string, a: string, b?: string) {
    const s = this.sel();
    if (!s || s.kind !== kind) return false;
    switch (s.kind) {
      case 'staff': return s.person === a;
      case 'group': return s.group === a;
      case 'army': return s.army === a;
      case 'formation': return s.army === a && s.formation === b;
    }
  }
  toggle(key: string) { this.closed.update(s => { const n = new Set(s); n.has(key) ? n.delete(key) : n.add(key); return n; }); }

  /** What the editor shows for the selected node. */
  readonly selected = computed(() => {
    const s = this.sel(), g = this.store.game();
    if (!s || !g) return null;
    switch (s.kind) {
      case 'staff': { const p = this.commander(s.person); return p ? { kind: s.kind, label: p.title, person: p, need: 0 } : null; }
      case 'group': { const gr = this.groups().find(x => x.id === s.group); return gr ? { kind: s.kind, label: gr.name, person: this.commander(gr.commanderId), need: GROUP_RANK } : null; }
      case 'army': { const a = g.armies.find(x => x.id === s.army); return a ? { kind: s.kind, label: a.name, person: this.commander(a.commanderId), need: ARMY_RANK, army: a } : null; }
      case 'formation': {
        const a = g.armies.find(x => x.id === s.army), f = a?.formations.find(x => x.name === s.formation);
        return a && f ? { kind: s.kind, label: `${f.name} · ${a.name}`, person: this.commander(f.commanderId), need: this.required(f), army: a, formation: f.name } : null;
      }
    }
  });
  required(f: Formation) { return /division|corps/i.test(f.name) ? 2 : 1; }

  /** Generals who could take the selected command, most senior first. */
  readonly candidates = computed(() => {
    const cur = this.selected()?.person?.id;
    return this.store.cast(this.me()).filter(c => c.role === 'general' && c.id !== cur)
      .sort((a, b) => (b.rank ?? 0) - (a.rank ?? 0) || b.skill - a.skill);
  });
  postOf(c: Character) {
    const g = this.store.game();
    if (c.post?.startsWith('grp:')) return this.groups().find(x => x.id === c.post!.slice(4))?.name ?? 'army group';
    if (c.post?.startsWith('div:')) return c.post.split(':').slice(2).join(':');
    const a = g?.armies.find(x => x.commanderId === c.id);
    return a ? a.name : 'unassigned';
  }
  neighbours(a: Army) { return this.store.myArmies().filter(o => o.id !== a.id && o.province === a.province && (o.lentBy ?? null) === (a.lentBy ?? null)); }

  // ---- orders ----
  promote(c: Character, how: 'up' | 'down') {
    if (how === 'down' && !confirm(`Demote ${c.name}? They will not forget it.`)) return;
    void this.store.command({ type: 'promote_officer', target: c.id, text: how });
  }
  assign() {
    const s = this.sel(), who = this.pick();
    if (!s || !who) return;
    if (s.kind === 'group') void this.store.command({ type: 'assign_commander', army: s.group, text: who });
    else if (s.kind === 'army') void this.store.command({ type: 'assign_commander', army: s.army, text: who });
    else if (s.kind === 'formation') void this.store.command({ type: 'assign_commander', army: s.army, target: s.formation, text: who });
    this.pick.set('');
  }
  formGroup() {
    void this.store.command({ type: 'form_army_group', text: this.groupName().trim().replaceAll(',', ' ') });
    this.groupName.set('');
  }
  renameGroup() {
    const s = this.sel();
    if (s?.kind !== 'group') return;
    void this.store.command({ type: 'rename_army_group', target: s.group, text: this.rename().trim() });
    this.rename.set('');
  }
  disband() {
    const s = this.sel();
    if (s?.kind !== 'group' || !confirm('Disband this army group? Its armies answer to the high command directly.')) return;
    void this.store.command({ type: 'disband_army_group', target: s.group });
    this.sel.set(null);
  }
  setGroup(army: string, group: string) { void this.store.command({ type: 'set_army_group', army, target: group || 'none' }); }
  transfer(from: string, formation: string) {
    void this.store.command({ type: 'transfer_formation', army: from, target: this.moveTo(), text: formation });
    this.moveTo.set(''); this.sel.set(null);
  }

  // ---- drag and drop ----
  dragArmy(e: DragEvent, army: string) { this.drag = { kind: 'army', army }; e.dataTransfer?.setData('text/plain', army); }
  dragFormation(e: DragEvent, army: string, formation: string) { e.stopPropagation(); this.drag = { kind: 'formation', army, formation }; e.dataTransfer?.setData('text/plain', formation); }
  onDragOver(e: DragEvent, group: string) { if (this.drag?.kind === 'army') { e.preventDefault(); this.dropOn.set(group); } }
  onDragOverArmy(e: DragEvent, a: Army) {
    const d = this.drag;
    if (d?.kind === 'formation' && d.army !== a.id && this.neighbours(a).some(o => o.id === d.army)) { e.preventDefault(); e.stopPropagation(); this.dropOn.set(a.id); }
  }
  dropArmy(e: DragEvent, group: string) {
    e.preventDefault(); this.dropOn.set(null);
    const d = this.drag; this.drag = null;
    if (d?.kind === 'army') this.setGroup(d.army, group);
  }
  dropFormation(e: DragEvent, a: Army) {
    const d = this.drag;
    if (d?.kind !== 'formation') return;
    e.preventDefault(); e.stopPropagation(); this.dropOn.set(null); this.drag = null;
    void this.store.command({ type: 'transfer_formation', army: d.army, target: a.id, text: d.formation });
  }
}
