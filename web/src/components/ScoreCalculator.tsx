import { useMemo, useState } from 'react'
import { scoreDeal, type DealInput } from '../lib/blot'

const CONTRACTS = Array.from({ length: 9 }, (_, i) => i + 8) // 8…16

export default function ScoreCalculator() {
  const [d, setD] = useState<DealInput>({
    contract: 10, game: 'trump', double: 'none', bidderCardPoints: 98, bidderCombos: 20, defenderCombos: 0, kaput: false,
  })
  const r = useMemo(() => scoreDeal(d), [d])
  const set = <K extends keyof DealInput>(k: K, v: DealInput[K]) => setD((s) => ({ ...s, [k]: v }))

  return (
    <div className="calc">
      <div className="calc__form">
        <label>
          <span>Заявка</span>
          <select value={d.contract} onChange={(e) => set('contract', Number(e.target.value))}>
            {CONTRACTS.map((c) => <option key={c} value={c}>{c} ({c * 10} очков)</option>)}
          </select>
        </label>
        <fieldset className="seg">
          <legend>Игра</legend>
          <button type="button" aria-pressed={d.game === 'trump'} onClick={() => set('game', 'trump')}>С козырем</button>
          <button type="button" aria-pressed={d.game === 'boy'} onClick={() => set('game', 'boy')}>Бой</button>
        </fieldset>
        <fieldset className="seg">
          <legend>Контра</legend>
          <button type="button" aria-pressed={d.double === 'none'} onClick={() => set('double', 'none')}>Нет</button>
          <button type="button" aria-pressed={d.double === 'kontra'} onClick={() => set('double', 'kontra')}>Контра</button>
          <button type="button" aria-pressed={d.double === 'rekontra'} onClick={() => set('double', 'rekontra')}>Реконтра</button>
        </fieldset>
        <label>
          <span>Очки заказавших во взятках: <b>{d.bidderCardPoints}</b> из 162</span>
          <input type="range" min={0} max={162} value={d.bidderCardPoints} disabled={d.kaput}
            onChange={(e) => set('bidderCardPoints', Number(e.target.value))} />
        </label>
        <div className="calc__row">
          <label>
            <span>Комбинации заказавших</span>
            <select value={d.bidderCombos} onChange={(e) => set('bidderCombos', Number(e.target.value))}>
              {[0, 20, 40, 50, 70, 100, 120, 150, 200, 220].map((v) => <option key={v} value={v}>{v}</option>)}
            </select>
          </label>
          <label>
            <span>Комбинации соперников</span>
            <select value={d.defenderCombos} onChange={(e) => set('defenderCombos', Number(e.target.value))}>
              {[0, 20, 40, 50, 70, 100, 120, 150, 200, 220].map((v) => <option key={v} value={v}>{v}</option>)}
            </select>
          </label>
        </div>
        <label className="check">
          <input type="checkbox" checked={d.kaput}
            onChange={(e) => setD((s) => ({ ...s, kaput: e.target.checked, bidderCardPoints: e.target.checked ? 162 : s.bidderCardPoints }))} />
          <span>Капот — заказавшие взяли все 8 взяток</span>
        </label>
      </div>

      <div className={`calc__result ${r.made ? 'is-made' : 'is-failed'}`} aria-live="polite">
        <p className="calc__verdict">{r.made ? 'Контракт выполнен' : 'Внутри — контракт не выполнен'}</p>
        <div className="calc__scores">
          <div><span>Заказавшие</span><b>{r.bidderScore}</b></div>
          <div><span>Соперники</span><b>{r.defenderScore}</b></div>
        </div>
        <ol className="calc__explain">
          {r.explain.map((t) => <li key={t}>{t}</li>)}
        </ol>
      </div>
    </div>
  )
}
