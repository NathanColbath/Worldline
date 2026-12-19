import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { GameStore } from './game.store';
import { StartScreenComponent } from './start/start-screen.component';
import { GameScreenComponent } from './game/game-screen.component';
import { SettingsDialogComponent } from './settings/settings-dialog.component';

@Component({
  selector: 'app-root',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [StartScreenComponent, GameScreenComponent, SettingsDialogComponent],
  template: `
    @if (store.game()) { <wl-game-screen /> } @else { <wl-start-screen /> }
    @if (store.settingsOpen()) { <wl-settings-dialog (closed)="store.settingsOpen.set(false)" /> }
  `,
})
export class App {
  readonly store = inject(GameStore);
}
