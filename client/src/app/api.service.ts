import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AircraftDesign, Briefing, Catalogue, ShipDesign, GameState, JobInfo, MapData, OperationPlan, ProviderInfo, SavedGame, Scenario, SettingsView, TurnReport, WorldAction, InstitutionCatalogue, OrderPreview } from './models';

@Injectable({ providedIn: 'root' })
export class ApiService {
  private http = inject(HttpClient);

  map(file = 'world.json') { return firstValueFrom(this.http.get<MapData>(`/map/${file}?v=2.1`)); }
  scenarios() { return firstValueFrom(this.http.get<Scenario[]>('/api/scenarios')); }
  providers() { return firstValueFrom(this.http.get<ProviderInfo[]>('/api/providers')); }
  settings() { return firstValueFrom(this.http.get<SettingsView>('/api/settings')); }
  saveSettings(body: object) { return firstValueFrom(this.http.put<SettingsView>('/api/settings', body)); }
  testProvider(id: string) { return firstValueFrom(this.http.post<{ ok: boolean; message: string }>(`/api/settings/test/${id}`, {})); }
  jobs(id: string) { return firstValueFrom(this.http.get<JobInfo[]>(`/api/games/${id}/jobs`)); }
  redesignFlag(id: string, nation: string) { return firstValueFrom(this.http.post<JobInfo>(`/api/games/${id}/jobs/flag/${nation}`, {})); }
  games() { return firstValueFrom(this.http.get<SavedGame[]>('/api/games')); }
  load(id: string) { return firstValueFrom(this.http.get<GameState>(`/api/games/${id}`)); }
  remove(id: string) { return firstValueFrom(this.http.delete(`/api/games/${id}`)); }
  create(scenarioId: string, nation: string, provider: string, difficulty = 'normal', realism = 'cinematic', playerName = '') {
    return firstValueFrom(this.http.post<GameState>('/api/games', { scenarioId, nation, provider, difficulty, realism, playerName }));
  }
  command(id: string, cmd: WorldAction) {
    return firstValueFrom(this.http.post<{ result: string; state: GameState }>(`/api/games/${id}/commands`, cmd));
  }
  turn(id: string, orderList: string[], provider: string) {
    return firstValueFrom(this.http.post<{ report: TurnReport; state: GameState }>(`/api/games/${id}/turn`, { orderList, provider }));
  }
  talk(id: string, target: { conversationId?: string; characterId?: string; nation?: string }, message: string, provider: string, speaker?: string) {
    return firstValueFrom(this.http.post<{ conversationId: string; state: GameState }>(`/api/games/${id}/talk`, { ...target, message, provider, speaker }));
  }
  summit(id: string, nations: string[], subject: string) {
    return firstValueFrom(this.http.post<{ conversationId: string; state: GameState }>(`/api/games/${id}/summit`, { nations, subject }));
  }
  participants(id: string, conversationId: string, change: { add?: string; remove?: string }) {
    return firstValueFrom(this.http.post<{ conversationId: string; state: GameState }>(`/api/games/${id}/conversations/${conversationId}/participants`, change));
  }
  deal(id: string, conversationId: string, dealId: string, verb: 'sign' | 'decline') {
    return firstValueFrom(this.http.post<{ result: string; state: GameState }>(`/api/games/${id}/conversations/${conversationId}/deals/${dealId}/${verb}`, {}));
  }
  markRead(id: string, conversationId: string) { return firstValueFrom(this.http.post(`/api/games/${id}/conversations/${conversationId}/read`, {})); }
  decide(id: string, choiceId: string, option: string) { return firstValueFrom(this.http.post<{ result: string; state: GameState }>(`/api/games/${id}/choices/${choiceId}/${option}`, {})); }
  peacePreview(id: string, target: string, text: string) { return firstValueFrom(this.http.post<{ chance: number; why: string }>(`/api/games/${id}/peace/preview`, { target, text })); }
  previewOrder(id: string, text: string) { return firstValueFrom(this.http.post<OrderPreview>(`/api/games/${id}/orders/preview`, { text })); }
  enhanceOrder(id: string, text: string, provider: string) { return firstValueFrom(this.http.post<{ text: string; provider: string }>(`/api/games/${id}/orders/enhance`, { text, provider })); }
  setOptions(id: string, body: { difficulty?: string; realism?: string; playerName?: string; fog?: boolean }) { return firstValueFrom(this.http.put<{ state: GameState }>(`/api/games/${id}/options`, body)); }
  highCommand(id: string) { return firstValueFrom(this.http.get<Briefing[]>(`/api/games/${id}/highcommand`)); }
  previewAircraft(id: string, body: { name: string; hull: string; modules: string[] }) { return firstValueFrom(this.http.post<AircraftDesign>(`/api/games/${id}/aircraft/preview`, body)); }
  saveAircraft(id: string, body: { name: string; hull: string; modules: string[] }) { return firstValueFrom(this.http.post<{ design: AircraftDesign; state: GameState }>(`/api/games/${id}/aircraft`, body)); }
  deleteAircraft(id: string, designId: string) { return firstValueFrom(this.http.delete<{ state: GameState }>(`/api/games/${id}/aircraft/${designId}`)); }
  askAdviser(id: string, message: string, provider: string) { return firstValueFrom(this.http.post<{ state: GameState }>(`/api/games/${id}/advisor`, { message, provider })); }
  adviserOrder(id: string, oid: string, verb: 'do' | 'cancel') { return firstValueFrom(this.http.post<{ result: string; queue: string | null; state: GameState }>(`/api/games/${id}/advisor/orders/${oid}/${verb}`, {})); }
  clearAdviser(id: string) { return firstValueFrom(this.http.delete<{ state: GameState }>(`/api/games/${id}/advisor`)); }
  institutionsCatalogue() { return firstValueFrom(this.http.get<InstitutionCatalogue>('/api/institutions/catalogue')); }
  catalogue(era = 'modern') { return firstValueFrom(this.http.get<Catalogue>(`/api/navy/catalogue?era=${era}`)); }
  previewDesign(id: string, body: { name: string; hull: string; modules: string[] }) { return firstValueFrom(this.http.post<ShipDesign>(`/api/games/${id}/designs/preview`, body)); }
  saveDesign(id: string, body: { name: string; hull: string; modules: string[] }) { return firstValueFrom(this.http.post<{ design: ShipDesign; state: GameState }>(`/api/games/${id}/designs`, body)); }
  deleteDesign(id: string, designId: string) { return firstValueFrom(this.http.delete<{ state: GameState }>(`/api/games/${id}/designs/${designId}`)); }
  plan(id: string, armies: string[], province: string) {
    return firstValueFrom(this.http.post<OperationPlan>(`/api/games/${id}/plan`, { armies, province }));
  }
}

export function errorText(e: unknown): string {
  const err = e as { error?: { error?: string; title?: string } | string; message?: string; status?: number };
  if (err?.status === 0) return 'Cannot reach the Worldline server. Is it running on port 5080?';
  if (typeof err?.error === 'object' && err.error?.error) return err.error.error;
  if (typeof err?.error === 'string' && err.error) return err.error;
  return err?.message ?? 'Something went wrong.';
}
