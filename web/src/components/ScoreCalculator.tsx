import { useMemo, useState } from 'react'
import { scoreDeal, TOTAL_POINTS, type DealInput } from '../lib/blot'

const CONTRACTS = Array.from({ length: 19 }, (_, i) => i + 8) // 8…26
const COMBOS = [0, 20, 40, 50, 70, 100, 120, 150, 200, 220]

export default function ScoreCalculator() {
  const [d, setD] = useState<DealInput>({
    contract: 10, game: 'trump', kind: 'normal', double: 'none',
    bidderCardPoints: 98, bidderCombos: 20, defenderCombos: 0, tricks: 'some',
  })
  const r = useMemo(() => scoreDeal(d), [d])
  const set = <K extends keyof DealInput>(k: K, v: DealInput[K]) => setD((s) => ({ ...s, [k]: v }))
  const total = TOTAL_POINTS[d.game]

  return (
    <div className="calc">
      <div className="calc__form">
        <div className="calc__row">
          <label>
            <span>Заявка</span>
            <select value={d.contract} onChange={(e) => set('contract', Number(e.target.value))}>
              {CONTRACTS.map((c) => <option key={c} value={c}>{c} ({c * 10} очков)</option>)}
            </select>
          </label>
          <label>
            <span>Вид заявки</span>
            <select value={d.kind} onChange={(e) => set('kind', e.target.value as DealInput['kind'])}>
              <option value="normal">Обычная</option>
              <option value="capot">Капут</option>
              <option value="kananch">Кананч</option>
            </select>
          </label>
        </div>
        <fieldset className="seg">
          <legend>Игра</legend>
          <button type="button" aria-pressed={d.game === 'trump'} onClick={() => setD((s) => ({ ...s, game: 'trump', bidderCardPoints: Math.min(s.bidderCardPoints, 162) }))}>С козырем</button>
          <button type="button" aria-pressed={d.game === 'boy'} onClick={() => setD((s) => ({ ...s, game: 'boy', bidderCardPoints: Math.min(s.bidderCardPoints, 162) }))}>Бой</button>
          <button type="button" aria-pressed={d.game === 'all'} onClick={() => set('game', 'all')}>Все козыря</button>
        </fieldset>
        <fieldset className="seg">
          <legend>Контра</legend>
          <button type="button" aria-pressed={d.double === 'none'} onClick={() => set('double', 'none')}>Нет</button>
          <button type="button" aria-pressed={d.double === 'kontra'} onClick={() => set('double', 'kontra')}>Контра</button>
          <button type="button" aria-pressed={d.double === 'rekontra'} onClick={() => set('double', 'rekontra')}>Реконтра</button>
        </fieldset>
        <label>
          <span>Взятки пары, взявшей базар</span>
          <select value={d.tricks} onChange={(e) => set('tricks', e.target.value as DealInput['tricks'])}>
            <option value="some">Обычная раздача</option>
            <option value="all">Все 8 взяток у пары (капут)</option>
            <option value="solo">Все 8 взяток у одного (кананч)</option>
            <option value="none">Ни одной взятки (обратный капут)</option>
          </select>
        </label>
        <label>
          <span>Очки во взятках: <b>{d.tricks === 'some' ? d.bidderCardPoints : d.tricks === 'none' ? 0 : total}</b> из {total}</span>
          <input type="range" min={0} max={total} value={Math.min(d.bidderCardPoints, total)} disabled={d.tricks !== 'some'}
            onChange={(e) => set('bidderCardPoints', Number(e.target.value))} />
        </label>
        <div className="calc__row">
          <label>
            <span>Бонусы взявших базар</span>
            <select value={d.bidderCombos} onChange={(e) => set('bidderCombos', Number(e.target.value))}>
              {COMBOS.map((v) => <option key={v} value={v}>{v}</option>)}
            </select>
          </label>
          <label>
            <span>Бонусы соперников</span>
            <select value={d.defenderCombos} onChange={(e) => set('defenderCombos', Number(e.target.value))}>
              {COMBOS.map((v) => <option key={v} value={v}>{v}</option>)}
            </select>
          </label>
        </div>
      </div>

      <div className={`calc__result ${r.made ? 'is-made' : 'is-failed'}`} aria-live="polite">
        <p className="calc__verdict">
          {r.reverseCapot ? 'Обратный капут — матч проигран' : r.endsMatch ? 'Капут с контрой — матч выигран' : r.made ? 'Контракт выполнен' : 'Контракт провален'}
        </p>
        <div className="calc__scores">
          <div><span>Взявшие базар</span><b>{r.bidderScore}</b></div>
          <div><span>Соперники</span><b>{r.defenderScore}</b></div>
        </div>
        <ol className="calc__explain">
          {r.explain.map((t) => <li key={t}>{t}</li>)}
        </ol>
      </div>
    </div>
  )
}
