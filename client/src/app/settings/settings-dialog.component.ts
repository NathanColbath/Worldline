import { ChangeDetectionStrategy, Component, inject, output, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ApiService, errorText } from '../api.service';
import { GameStore } from '../game.store';
import { ProviderSettings, SettingsView } from '../models';

type Provider = 'claude' | 'deepseek' | 'venice';

@Component({
  selector: 'wl-settings-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, DecimalPipe],
  template: `
    <div class="backdrop" (click)="closed.emit()"></div>
    <section class="dialog" role="dialog" aria-label="Settings">
      <header>
        <h2>Settings</h2>
        <button type="button" class="x" (click)="closed.emit()" aria-label="Close">✕</button>
      </header>
      <p class="intro">
        API keys are sent only to your local Worldline server, encrypted on disk with ASP.NET data protection,
        and never shown in full again. Tests list models only and cost nothing.
      </p>

      @if (view(); as v) {
        @for (p of providers; track p.id) {
          <div class="provider">
            <div class="title">
              <h3>{{ p.name }}</h3>
              <span class="status" [class.ok]="cfg(v, p.id).configured">
                {{ cfg(v, p.id).configured ? 'Key ' + cfg(v, p.id).hint + sourceText(cfg(v, p.id).source) : 'No key' }}
              </span>
            </div>
            <label>API key
              <input type="password" autocomplete="off" spellcheck="false" [placeholder]="cfg(v, p.id).configured ? 'Enter a new key to replace it' : p.placeholder"
                     [ngModel]="keys[p.id]()" (ngModelChange)="keys[p.id].set($event)" />
            </label>
            @if (p.id === 'venice') {
              <label>Model <span class="sub">(blank = Venice's default; Test connection loads the list)</span>
                <input type="text" list="venice-models" autocomplete="off" spellcheck="false" placeholder="Venice default"
                       [ngModel]="models.venice() ?? v.venice.model" (ngModelChange)="models.venice.set($event)" />
                <datalist id="venice-models">
                  @for (m of v.venice.modelDetails; track m.id) {
                    <option [value]="m.id">{{ m.name }}{{ m.isDefault ? ' · default' : '' }}{{ m.contextTokens ? ' · ' + (m.contextTokens / 1000 | number: '1.0-0') + 'k ctx' : '' }}{{ m.supportsSchema ? ' · structured output' : '' }}</option>
                  }
                </datalist>
              </label>
            } @else {
              <label>Model
                <select [ngModel]="models[p.id]() || cfg(v, p.id).model" (ngModelChange)="models[p.id].set($event)">
                  @for (m of cfg(v, p.id).models; track m) { <option [value]="m">{{ m }}</option> }
                </select>
              </label>
            }
            <div class="row">
              <button type="button" class="primary" [disabled]="busy()" (click)="save(p.id)">Save</button>
              <button type="button" [disabled]="busy() || !cfg(v, p.id).configured" (click)="test(p.id)">Test connection</button>
              @if (cfg(v, p.id).source === 'app') {
                <button type="button" class="danger" [disabled]="busy()" (click)="remove(p.id)">Remove key</button>
              }
            </div>
            @if (results[p.id](); as r) { <p class="result" [class.bad]="!r.ok">{{ r.message }}</p> }
            <p class="help">{{ p.help }}</p>
          </div>
        }
      } @else if (error()) {
        <p class="result bad">{{ error() }}</p>
      } @else {
        <p class="intro">Loading…</p>
      }
    </section>
  `,
  styles: `
    .backdrop { position: fixed; inset: 0; background: rgba(5, 8, 14, 0.7); z-index: 30; }
    .dialog { position: fixed; z-index: 31; top: 50%; left: 50%; transform: translate(-50%, -50%); width: min(560px, 94vw);
      max-height: 90vh; overflow-y: auto; background: #10161f; border: 1px solid #2b3a58; border-radius: 12px; padding: 20px 22px; }
    header { display: flex; justify-content: space-between; align-items: center; }
    h2 { margin: 0; font-family: Georgia, serif; font-size: 24px; color: #f4e7c5; }
    .x { background: none !important; border: none !important; font-size: 18px; color: #a89f8a !important; }
    .intro { color: #a89f8a; font-size: 13px; margin: 8px 0 14px; }
    .provider { background: #151d2a; border: 1px solid #2a3342; border-radius: 10px; padding: 14px 16px; margin-bottom: 12px; }
    .title { display: flex; justify-content: space-between; align-items: baseline; margin-bottom: 8px; }
    h3 { margin: 0; font-size: 16px; }
    .status { font-size: 12px; color: #c9a2a2; } .status.ok { color: #8fd18a; }
    label { display: flex; flex-direction: column; gap: 4px; font-size: 12px; color: #a89f8a; margin-bottom: 10px; }
    .row { display: flex; gap: 8px; flex-wrap: wrap; }
    .danger:hover { border-color: #a04048 !important; color: #ff8a8a; }
    .result { font-size: 13px; margin: 10px 0 0; color: #8fd18a; } .result.bad { color: #ff9a8a; }
    .help { font-size: 12px; color: #847c6a; margin: 10px 0 0; }
    .sub { color: #766f5f; }
  `,
})
export class SettingsDialogComponent {
  private api = inject(ApiService);
  private store = inject(GameStore);
  readonly closed = output<void>();

  readonly providers = [
    { id: 'claude' as Provider, name: 'Claude (Anthropic)', placeholder: 'sk-ant-…',
      help: 'Create a key at platform.claude.com under API keys. Opus 5.5 gives the richest turns; Haiku is cheapest.' },
    { id: 'deepseek' as Provider, name: 'DeepSeek', placeholder: 'sk-…',
      help: 'Create a key at platform.deepseek.com under API keys. deepseek-chat is faster; deepseek-reasoner thinks longer.' },
    { id: 'venice' as Provider, name: 'Venice', placeholder: 'Venice API key',
      help: 'Create a key at venice.ai under Settings → API. Pick a model marked "structured output" for the most reliable turns; others work but are parsed leniently.' },
  ];

  readonly view = signal<SettingsView | null>(null);
  readonly error = signal<string | null>(null);
  readonly busy = signal(false);
  readonly keys = { claude: signal(''), deepseek: signal(''), venice: signal('') };
  /** For Venice, null = untouched and '' = use Venice's default model. */
  readonly models = { claude: signal(''), deepseek: signal(''), venice: signal<string | null>(null) };
  readonly results = {
    claude: signal<{ ok: boolean; message: string } | null>(null),
    deepseek: signal<{ ok: boolean; message: string } | null>(null),
    venice: signal<{ ok: boolean; message: string } | null>(null),
  };

  constructor() {
    this.api.settings().then(v => this.view.set(v)).catch(e => this.error.set(errorText(e)));
  }

  cfg(v: SettingsView, id: Provider): ProviderSettings { return id === 'claude' ? v.claude : id === 'venice' ? v.venice : v.deepSeek; }
  sourceText(source: string) {
    return source === 'environment' ? ' (from environment variable)' : source === 'config' ? ' (from user-secrets)' : ' saved';
  }

  async save(id: Provider) {
    const key = this.keys[id]().trim();
    const model = this.models[id]();
    const body = id === 'claude' ? { claudeKey: key || null, claudeModel: model || null }
      : id === 'venice' ? { veniceKey: key || null, veniceModel: model === null ? null : model.trim() }
      : { deepSeekKey: key || null, deepSeekModel: model || null };
    await this.run(id, body, key ? 'Saved. Testing…' : 'Saved.');
    if (id === 'venice') this.models.venice.set(null);
    this.keys[id].set('');
    if (key) await this.test(id);
  }

  async remove(id: Provider) {
    await this.run(id, id === 'claude' ? { claudeKey: '' } : id === 'venice' ? { veniceKey: '' } : { deepSeekKey: '' }, 'Key removed.');
  }

  async test(id: Provider) {
    this.busy.set(true);
    try {
      this.results[id].set(await this.api.testProvider(id));
      // A Venice test loads its live model list; refresh so the model suggestions appear.
      if (id === 'venice') this.view.set(await this.api.settings());
    }
    catch (e) { this.results[id].set({ ok: false, message: errorText(e) }); }
    finally { this.busy.set(false); }
  }

  private async run(id: Provider, body: object, message: string) {
    this.busy.set(true);
    try {
      this.view.set(await this.api.saveSettings(body));
      this.results[id].set({ ok: true, message });
      this.store.providers.set(await this.api.providers());
    } catch (e) {
      this.results[id].set({ ok: false, message: errorText(e) });
    } finally {
      this.busy.set(false);
    }
  }
}
