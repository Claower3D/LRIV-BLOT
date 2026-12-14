// 3D-сцена первого экрана: бархатный стол, колода, раздача четырёх козырей,
// стопки фишек. Стол можно покрутить мышью или пальцем, карта под курсором приподнимается.
import * as THREE from 'three'
import { CARD_H, CARD_W, CHIP_COLORS, cardBack, cardFace, chipSide, chipTop, felt } from './textures'

const CW = 0.63
const CH = CW * (CARD_H / CARD_W)
const THICK = 0.012
const HAND: [string, string][] = [['J', '♣'], ['9', '♣'], ['A', '♣'], ['10', '♣']]

function roundedRectShape(w: number, h: number, r: number) {
  const s = new THREE.Shape()
  const x = -w / 2, y = -h / 2
  s.moveTo(x + r, y)
  s.lineTo(x + w - r, y)
  s.quadraticCurveTo(x + w, y, x + w, y + r)
  s.lineTo(x + w, y + h - r)
  s.quadraticCurveTo(x + w, y + h, x + w - r, y + h)
  s.lineTo(x + r, y + h)
  s.quadraticCurveTo(x, y + h, x, y + h - r)
  s.lineTo(x, y + r)
  s.quadraticCurveTo(x, y, x + r, y)
  return s
}

/** Плоская грань карты с UV 0..1 по всей площади. */
function faceGeometry(shape: THREE.Shape) {
  const geo = new THREE.ShapeGeometry(shape, 8)
  const pos = geo.attributes.position
  const uv = geo.attributes.uv
  for (let i = 0; i < pos.count; i++) uv.setXY(i, pos.getX(i) / CW + 0.5, pos.getY(i) / CH + 0.5)
  return geo
}

type CardObj = {
  group: THREE.Group
  front: THREE.Mesh
  startPos: THREE.Vector3
  startQuat: THREE.Quaternion
  endPos: THREE.Vector3
  endQuat: THREE.Quaternion
  up: THREE.Vector3
  delay: number
  hover: number
}

export type TableScene = { dispose: () => void }

export function createTableScene(container: HTMLElement, opts: { reducedMotion: boolean }): TableScene {
  const renderer = new THREE.WebGLRenderer({ antialias: true, alpha: true, powerPreference: 'high-performance' })
  renderer.setPixelRatio(Math.min(window.devicePixelRatio, 2))
  renderer.outputColorSpace = THREE.SRGBColorSpace
  renderer.toneMapping = THREE.NeutralToneMapping
  renderer.toneMappingExposure = 1.12
  renderer.shadowMap.enabled = true
  renderer.shadowMap.type = THREE.PCFShadowMap
  container.appendChild(renderer.domElement)

  const scene = new THREE.Scene()
  const camera = new THREE.PerspectiveCamera(34, 1, 0.1, 50)
  camera.position.set(0, 2.35, 3.55)
  camera.lookAt(0, 0.25, 0)

  // ---------- Свет: тёплый ключевой сверху, мягкий заполняющий, золотой контровой ----------
  scene.add(new THREE.HemisphereLight(0xfff1d6, 0x2a0408, 0.9))
  const key = new THREE.DirectionalLight(0xfff0d0, 2.4)
  key.position.set(1.6, 4, 2.2)
  key.castShadow = true
  key.shadow.mapSize.set(1024, 1024)
  key.shadow.camera.left = -3
  key.shadow.camera.right = 3
  key.shadow.camera.top = 3
  key.shadow.camera.bottom = -3
  key.shadow.bias = -0.0005
  key.shadow.radius = 4
  scene.add(key)
  const rim = new THREE.PointLight(0xe9b949, 6, 8)
  rim.position.set(-2.2, 1.6, -1.5)
  scene.add(rim)

  const root = new THREE.Group()
  scene.add(root)

  // ---------- Стол ----------
  const SX = 2.1, SZ = 1.4
  const table = new THREE.Mesh(
    new THREE.CylinderGeometry(1, 1, 0.08, 96),
    [
      new THREE.MeshStandardMaterial({ color: 0x2a1406, roughness: 0.6 }),
      new THREE.MeshStandardMaterial({ map: felt(renderer), roughness: 0.95 }),
      new THREE.MeshStandardMaterial({ color: 0x1a0a04 }),
    ],
  )
  table.scale.set(SX, 1, SZ)
  table.position.y = -0.04
  table.receiveShadow = true
  root.add(table)

  const ringMat = (color: number, metal: number, rough: number) => new THREE.MeshStandardMaterial({ color, metalness: metal, roughness: rough })
  const rail = new THREE.Mesh(new THREE.TorusGeometry(1.03, 0.07, 18, 160), ringMat(0x3a1e08, 0.2, 0.45))
  rail.rotation.x = Math.PI / 2
  rail.scale.set(SX, SZ, 1)
  rail.position.y = 0.01
  rail.castShadow = true
  root.add(rail)
  const gold = new THREE.Mesh(new THREE.TorusGeometry(0.965, 0.014, 12, 160), ringMat(0xe9b949, 1, 0.28))
  gold.rotation.x = Math.PI / 2
  gold.scale.set(SX, SZ, 1)
  gold.position.y = 0.012
  root.add(gold)

  // ---------- Карты ----------
  const shape = roundedRectShape(CW, CH, 0.04)
  const fGeo = faceGeometry(shape)
  const edgeGeo = new THREE.ExtrudeGeometry(shape, { depth: THICK, bevelEnabled: false, curveSegments: 8 })
  edgeGeo.translate(0, 0, -THICK / 2)
  const edgeMat = new THREE.MeshStandardMaterial({ color: 0xc9a258, roughness: 0.7 })
  const backTex = cardBack(renderer)
  const backMat = new THREE.MeshStandardMaterial({ map: backTex, roughness: 0.85, transparent: true, alphaTest: 0.5 })

  function makeCard(faceTex: THREE.Texture | null) {
    const g = new THREE.Group()
    const edge = new THREE.Mesh(edgeGeo, edgeMat)
    edge.castShadow = true
    g.add(edge)
    const front = new THREE.Mesh(fGeo, faceTex ? new THREE.MeshStandardMaterial({ map: faceTex, roughness: 0.85, transparent: true, alphaTest: 0.5 }) : backMat)
    front.position.z = THICK / 2 + 0.0005
    g.add(front)
    const back = new THREE.Mesh(fGeo, backMat)
    back.rotation.y = Math.PI
    back.position.z = -THICK / 2 - 0.0005
    g.add(back)
    return { g, front }
  }

  // колода рубашкой вверх
  const deckPos = new THREE.Vector3(1.25, 0, -0.45)
  const deckQuat = new THREE.Quaternion().setFromEuler(new THREE.Euler(Math.PI / 2, 0, 0.35)) // рубашкой вверх
  for (let i = 0; i < 6; i++) {
    const { g } = makeCard(null)
    g.position.copy(deckPos).setY(THICK / 2 + i * THICK)
    g.quaternion.copy(deckQuat)
    root.add(g)
  }

  // Конечные позиции веера считаем через невидимые «пустышки»
  const fan = new THREE.Group()
  fan.position.set(-0.05, 0.62, 0.32)
  fan.rotation.x = -0.42
  root.add(fan)
  const cards: CardObj[] = HAND.map(([rank, suit], i) => {
    const off = i - 1.5
    const dummy = new THREE.Object3D()
    dummy.position.set(off * 0.34, -Math.abs(off) * 0.05, i * 0.004)
    dummy.rotation.z = -off * 0.17
    fan.add(dummy)
    fan.updateMatrixWorld(true)
    const endPos = new THREE.Vector3()
    const endQuat = new THREE.Quaternion()
    dummy.getWorldPosition(endPos)
    dummy.getWorldQuaternion(endQuat)
    // root совпадает с мировыми координатами на старте
    const { g, front } = makeCard(cardFace(rank, suit, renderer))
    root.add(g)
    const up = new THREE.Vector3(0, 1, 0.35).applyQuaternion(endQuat).normalize()
    return {
      group: g, front, endPos, endQuat, up,
      startPos: deckPos.clone().setY(0.1 + i * 0.01),
      startQuat: deckQuat.clone(),
      delay: 0.35 + i * 0.22,
      hover: 0,
    }
  })

  // ---------- Фишки ----------
  const chipGeo = new THREE.CylinderGeometry(0.115, 0.115, 0.024, 48)
  const chipMats: Record<string, THREE.Material[]> = {}
  for (const [name, p] of Object.entries(CHIP_COLORS)) {
    const side = chipSide(p, renderer)
    side.wrapS = THREE.RepeatWrapping
    side.repeat.set(3, 1)
    const top = new THREE.MeshStandardMaterial({ map: chipTop(p, renderer), roughness: 0.35, metalness: 0.05 })
    chipMats[name] = [new THREE.MeshStandardMaterial({ map: side, roughness: 0.4 }), top, top]
  }
  const stacks: [string, number, number, number][] = [
    ['red', 6, -1.32, 0.4], ['black', 4, -1.08, 0.64], ['yellow', 9, -1.12, 0.18], ['green', 3, -0.86, 0.46],
    ['yellow', 5, 1.38, 0.42], ['red', 3, 1.16, 0.66],
  ]
  for (const [color, n, x, z] of stacks) {
    for (let k = 0; k < n; k++) {
      const m = new THREE.Mesh(chipGeo, chipMats[color])
      m.position.set(x + (Math.random() - 0.5) * 0.012, 0.012 + k * 0.025, z + (Math.random() - 0.5) * 0.012)
      m.rotation.y = Math.random() * Math.PI
      m.castShadow = true
      m.receiveShadow = true
      root.add(m)
    }
  }

  // ---------- Взаимодействие ----------
  const pointer = new THREE.Vector2(9, 9)
  const ray = new THREE.Raycaster()
  let dragging = false
  let lastX = 0
  let rotTarget = 0
  let rot = 0
  const el = renderer.domElement
  el.style.touchAction = 'pan-y'
  el.style.cursor = 'grab'
  const onDown = (e: PointerEvent) => { dragging = true; lastX = e.clientX; el.setPointerCapture(e.pointerId); el.style.cursor = 'grabbing' }
  const onMove = (e: PointerEvent) => {
    const r = el.getBoundingClientRect()
    pointer.set(((e.clientX - r.left) / r.width) * 2 - 1, -((e.clientY - r.top) / r.height) * 2 + 1)
    if (dragging) {
      rotTarget = THREE.MathUtils.clamp(rotTarget + (e.clientX - lastX) * 0.006, -0.75, 0.75)
      lastX = e.clientX
    }
  }
  const onUp = () => { dragging = false; el.style.cursor = 'grab' }
  const onLeave = () => pointer.set(9, 9)
  el.addEventListener('pointerdown', onDown)
  el.addEventListener('pointermove', onMove)
  el.addEventListener('pointerup', onUp)
  el.addEventListener('pointercancel', onUp)
  el.addEventListener('pointerleave', onLeave)

  // ---------- Размер ----------
  const resize = () => {
    const w = container.clientWidth, h = container.clientHeight
    renderer.setSize(w, h, false)
    camera.aspect = w / h
    // отъезжаем так, чтобы стол целиком помещался по ширине при любом соотношении сторон
    const aspect = w / h
    const dist = THREE.MathUtils.clamp(7.7 / aspect, 4.9, 10)
    camera.position.set(0, dist * 0.62, dist * 0.82)
    camera.lookAt(0, 0.42, 0.05)
    camera.updateProjectionMatrix()
  }
  const ro = new ResizeObserver(resize)
  ro.observe(container)
  resize()

  // ---------- Анимация ----------
  const ease = (t: number) => 1 - Math.pow(1 - t, 3)
  const tmpPos = new THREE.Vector3()
  const tmpQ = new THREE.Quaternion()
  const t0 = performance.now()
  let frame = 0
  let visible = true
  const io = new IntersectionObserver(([e]) => { visible = e.isIntersecting })
  io.observe(container)

  const tick = () => {
    frame = requestAnimationFrame(tick)
    if (!visible) return
    const t = (performance.now() - t0) / 1000

    // наведение: какая карта под курсором
    ray.setFromCamera(pointer, camera)
    const hit = ray.intersectObjects(cards.map((c) => c.front), false)[0]

    for (const c of cards) {
      const p = opts.reducedMotion ? 1 : THREE.MathUtils.clamp((t - c.delay) / 0.9, 0, 1)
      const k = ease(p)
      tmpPos.lerpVectors(c.startPos, c.endPos, k)
      tmpPos.y += Math.sin(k * Math.PI) * 0.55 // дуга полёта
      tmpQ.slerpQuaternions(c.startQuat, c.endQuat, k)
      const isHover = p >= 1 && hit?.object === c.front
      c.hover += ((isHover ? 1 : 0) - c.hover) * 0.15
      tmpPos.addScaledVector(c.up, c.hover * 0.14)
      if (p >= 1 && !opts.reducedMotion) tmpPos.y += Math.sin(t * 1.3 + c.delay * 3) * 0.008 // лёгкое «дыхание»
      c.group.position.copy(tmpPos)
      c.group.quaternion.copy(tmpQ)
    }
    el.style.cursor = dragging ? 'grabbing' : hit ? 'pointer' : 'grab'

    if (!dragging) rotTarget *= 0.96 // плавно возвращается
    const sway = opts.reducedMotion ? 0 : Math.sin(t * 0.35) * 0.06
    rot += (rotTarget + sway - rot) * 0.08
    root.rotation.y = rot
    renderer.render(scene, camera)
  }
  tick()

  return {
    dispose() {
      cancelAnimationFrame(frame)
      ro.disconnect()
      io.disconnect()
      el.removeEventListener('pointerdown', onDown)
      el.removeEventListener('pointermove', onMove)
      el.removeEventListener('pointerup', onUp)
      el.removeEventListener('pointercancel', onUp)
      el.removeEventListener('pointerleave', onLeave)
      scene.traverse((o) => {
        const m = o as THREE.Mesh
        if (m.geometry) m.geometry.dispose()
        const mats = Array.isArray(m.material) ? m.material : m.material ? [m.material] : []
        for (const mat of mats) {
          ;(mat as THREE.MeshStandardMaterial).map?.dispose()
          mat.dispose()
        }
      })
      renderer.dispose()
      el.remove()
    },
  }
}
