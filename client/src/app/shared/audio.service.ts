import { Injectable, signal } from '@angular/core';

export type Mood = 'peace' | 'war' | 'crisis' | 'silent';
type Sfx = 'click' | 'stamp' | 'news' | 'battle' | 'alarm' | 'chime' | 'page';

const MIDI = (n: number) => 440 * Math.pow(2, (n - 69) / 12);

/**
 * Music and sound for the war room, generated live with the Web Audio API (no files). The score changes with the
 * player's situation: calm pads in peacetime, drums and low brass in war, a tense pulse in crisis or exile.
 * Browsers only allow sound after a click, so it starts on the first interaction.
 */
@Injectable({ providedIn: 'root' })
export class AudioService {
  readonly music = signal(localStorage.getItem('wl.music') !== 'off');
  readonly sfx = signal(localStorage.getItem('wl.sfx') !== 'off');
  readonly volume = signal(Number(localStorage.getItem('wl.volume') ?? 0.5));
  readonly mood = signal<Mood>('silent');

  private ctx: AudioContext | null = null;
  private master!: GainNode;
  private musicBus!: GainNode;
  private sfxBus!: GainNode;
  private echo!: DelayNode;
  private timer: ReturnType<typeof setInterval> | undefined;
  private nextAt = 0;
  private step = 0;
  private noise: AudioBuffer | null = null;

  constructor() {
    const unlock = () => { this.start(); window.removeEventListener('pointerdown', unlock); window.removeEventListener('keydown', unlock); };
    window.addEventListener('pointerdown', unlock);
    window.addEventListener('keydown', unlock);
  }

  private start() {
    if (this.ctx) { void this.ctx.resume(); return; }
    const AC = window.AudioContext || (window as unknown as { webkitAudioContext: typeof AudioContext }).webkitAudioContext;
    if (!AC) return;
    const ctx = new AC();
    this.ctx = ctx;
    this.master = ctx.createGain(); this.master.gain.value = this.volume(); this.master.connect(ctx.destination);
    this.musicBus = ctx.createGain(); this.musicBus.gain.value = this.music() ? 0.55 : 0;
    this.sfxBus = ctx.createGain(); this.sfxBus.gain.value = this.sfx() ? 0.9 : 0;
    // A warm room: a low-passed feedback echo under the music.
    this.echo = ctx.createDelay(1); this.echo.delayTime.value = 0.42;
    const fb = ctx.createGain(); fb.gain.value = 0.32;
    const tone = ctx.createBiquadFilter(); tone.type = 'lowpass'; tone.frequency.value = 1800;
    this.echo.connect(tone); tone.connect(fb); fb.connect(this.echo); tone.connect(this.master);
    this.musicBus.connect(this.master); this.musicBus.connect(this.echo);
    this.sfxBus.connect(this.master);
    const len = ctx.sampleRate * 1.5;
    this.noise = ctx.createBuffer(1, len, ctx.sampleRate);
    const d = this.noise.getChannelData(0);
    for (let i = 0; i < len; i++) d[i] = Math.random() * 2 - 1;
    this.nextAt = ctx.currentTime + 0.2;
    this.timer = setInterval(() => this.schedule(), 200);
  }

  setMusic(on: boolean) { this.music.set(on); localStorage.setItem('wl.music', on ? 'on' : 'off'); this.ramp(this.musicBus, on ? 0.55 : 0); }
  setSfx(on: boolean) { this.sfx.set(on); localStorage.setItem('wl.sfx', on ? 'on' : 'off'); this.ramp(this.sfxBus, on ? 0.9 : 0); }
  setVolume(v: number) { this.volume.set(v); localStorage.setItem('wl.volume', String(v)); this.ramp(this.master, v); }
  setMood(m: Mood) { if (m !== this.mood()) { this.mood.set(m); this.step = 0; } }

  private ramp(g: GainNode | undefined, v: number) {
    if (!this.ctx || !g) return;
    g.gain.cancelScheduledValues(this.ctx.currentTime);
    g.gain.setTargetAtTime(v, this.ctx.currentTime, 0.3);
  }

  // ---------------------------------------------------------------- music

  private schedule() {
    const ctx = this.ctx;
    if (!ctx || !this.music() || this.mood() === 'silent') { if (ctx) this.nextAt = Math.max(this.nextAt, ctx.currentTime + 0.1); return; }
    while (this.nextAt < ctx.currentTime + 1.2) {
      this.bar(this.mood(), this.nextAt, this.step++);
      this.nextAt += this.mood() === 'war' ? 2.4 : this.mood() === 'crisis' ? 1.6 : 4;
    }
  }

  private bar(mood: Mood, t: number, i: number) {
    if (mood === 'peace') {
      // D major, slow: I vi IV V, soft pads and an occasional pentatonic bell.
      const prog = [[62, 66, 69], [59, 62, 66], [55, 59, 62], [57, 61, 64]];
      const ch = prog[i % 4];
      for (const n of ch) this.pad(MIDI(n - 12), t, 4.2, 0.05, 'triangle', 900);
      this.pad(MIDI(ch[0] - 24), t, 4.2, 0.06, 'sine', 400);
      const penta = [74, 76, 78, 81, 83, 86];
      for (let k = 0; k < 3; k++) if (Math.random() < 0.55) this.bell(MIDI(penta[Math.floor(Math.random() * penta.length)]), t + k * 1.3 + Math.random() * 0.3, 0.05);
    } else if (mood === 'war') {
      // D minor: low drone, timpani on the beat, filtered brass chords i VI VII i.
      const prog = [[50, 53, 57], [46, 50, 53], [48, 52, 55], [50, 53, 57]];
      const ch = prog[i % 4];
      this.pad(MIDI(38), t, 2.5, 0.07, 'sawtooth', 220);
      for (const n of ch) this.pad(MIDI(n), t + 0.05, 2.3, 0.035, 'sawtooth', 700);
      for (let b = 0; b < 4; b++) this.drum(t + b * 0.6, b % 2 === 0 ? 0.5 : 0.28);
      if (i % 2 === 1) this.snare(t + 2.1, 0.12);
    } else if (mood === 'crisis') {
      // A pulsing minor second over a pedal, and a clock that will not stop ticking.
      this.pad(MIDI(45), t, 1.7, 0.06, 'sine', 300);
      this.pad(MIDI(57), t, 1.7, 0.03, 'triangle', 1200);
      this.pad(MIDI(58 + (i % 2)), t + 0.8, 0.9, 0.025, 'triangle', 1400);
      for (let k = 0; k < 4; k++) this.tick(t + k * 0.4, k === 0 ? 0.16 : 0.08);
    }
  }

  private pad(freq: number, t: number, dur: number, vol: number, type: OscillatorType, cutoff: number) {
    const ctx = this.ctx!;
    const g = ctx.createGain();
    const f = ctx.createBiquadFilter(); f.type = 'lowpass'; f.frequency.value = cutoff;
    g.gain.setValueAtTime(0.0001, t);
    g.gain.exponentialRampToValueAtTime(vol, t + Math.min(1.2, dur * 0.35));
    g.gain.exponentialRampToValueAtTime(0.0001, t + dur);
    for (const det of [-6, 6]) {
      const o = ctx.createOscillator(); o.type = type; o.frequency.value = freq; o.detune.value = det;
      o.connect(f); o.start(t); o.stop(t + dur + 0.05);
    }
    f.connect(g); g.connect(this.musicBus);
  }

  private bell(freq: number, t: number, vol: number) {
    const ctx = this.ctx!;
    const g = ctx.createGain(); g.gain.setValueAtTime(vol, t); g.gain.exponentialRampToValueAtTime(0.0001, t + 2.2);
    const o = ctx.createOscillator(); o.type = 'sine'; o.frequency.value = freq;
    const o2 = ctx.createOscillator(); o2.type = 'sine'; o2.frequency.value = freq * 2.76;
    const g2 = ctx.createGain(); g2.gain.value = 0.25;
    o.connect(g); o2.connect(g2); g2.connect(g); g.connect(this.musicBus);
    o.start(t); o2.start(t); o.stop(t + 2.3); o2.stop(t + 2.3);
  }

  private drum(t: number, vol: number, bus?: GainNode) {
    const ctx = this.ctx!;
    const o = ctx.createOscillator(); o.type = 'sine';
    o.frequency.setValueAtTime(110, t); o.frequency.exponentialRampToValueAtTime(42, t + 0.35);
    const g = ctx.createGain(); g.gain.setValueAtTime(vol, t); g.gain.exponentialRampToValueAtTime(0.0001, t + 0.6);
    o.connect(g); g.connect(bus ?? this.musicBus); o.start(t); o.stop(t + 0.65);
  }

  private burst(t: number, dur: number, vol: number, type: BiquadFilterType, freq: number, bus: GainNode, q = 1) {
    const ctx = this.ctx!;
    if (!this.noise) return;
    const s = ctx.createBufferSource(); s.buffer = this.noise;
    const f = ctx.createBiquadFilter(); f.type = type; f.frequency.value = freq; f.Q.value = q;
    const g = ctx.createGain(); g.gain.setValueAtTime(vol, t); g.gain.exponentialRampToValueAtTime(0.0001, t + dur);
    s.connect(f); f.connect(g); g.connect(bus); s.start(t, Math.random() * 0.5); s.stop(t + dur + 0.02);
  }

  private snare(t: number, vol: number) { this.burst(t, 0.18, vol, 'bandpass', 1800, this.musicBus, 0.7); }
  private tick(t: number, vol: number) { this.burst(t, 0.03, vol, 'highpass', 5000, this.musicBus); }

  // ---------------------------------------------------------------- sound effects

  play(kind: Sfx) {
    const ctx = this.ctx;
    if (!ctx || !this.sfx()) return;
    const t = ctx.currentTime + 0.01;
    switch (kind) {
      case 'click': this.burst(t, 0.025, 0.25, 'bandpass', 3200, this.sfxBus, 2); break;
      case 'page': this.burst(t, 0.22, 0.18, 'bandpass', 2400, this.sfxBus, 0.6); break;
      case 'stamp':
        this.drum(t, 0.7, this.sfxBus);
        this.burst(t, 0.12, 0.5, 'lowpass', 900, this.sfxBus);
        this.burst(t + 0.05, 0.35, 0.12, 'bandpass', 2600, this.sfxBus, 0.5);
        break;
      case 'news': for (let k = 0; k < 9; k++) this.burst(t + k * 0.07 + Math.random() * 0.02, 0.025, 0.3, 'bandpass', 2800 + Math.random() * 800, this.sfxBus, 3); break;
      case 'battle':
        for (let k = 0; k < 3; k++) { this.burst(t + k * 0.45, 1.4, 0.55, 'lowpass', 300, this.sfxBus); this.drum(t + k * 0.45, 0.5, this.sfxBus); }
        break;
      case 'alarm':
        for (let k = 0; k < 3; k++) {
          const o = ctx.createOscillator(); o.type = 'square';
          o.frequency.setValueAtTime(660, t + k * 0.5); o.frequency.setValueAtTime(495, t + k * 0.5 + 0.25);
          const f = ctx.createBiquadFilter(); f.type = 'lowpass'; f.frequency.value = 1500;
          const g = ctx.createGain(); g.gain.setValueAtTime(0.08, t + k * 0.5); g.gain.exponentialRampToValueAtTime(0.0001, t + k * 0.5 + 0.48);
          o.connect(f); f.connect(g); g.connect(this.sfxBus); o.start(t + k * 0.5); o.stop(t + k * 0.5 + 0.5);
        }
        break;
      case 'chime':
        for (const [k, n] of [[0, 79], [0.12, 83], [0.24, 86]] as const) {
          const o = ctx.createOscillator(); o.type = 'sine'; o.frequency.value = MIDI(n);
          const g = ctx.createGain(); g.gain.setValueAtTime(0.12, t + k); g.gain.exponentialRampToValueAtTime(0.0001, t + k + 1.2);
          o.connect(g); g.connect(this.sfxBus); o.start(t + k); o.stop(t + k + 1.3);
        }
        break;
    }
  }
}
