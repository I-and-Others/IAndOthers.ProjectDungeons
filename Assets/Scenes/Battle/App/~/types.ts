export type SkillSlot = {
    index: number
    id: string
    name: string
    iconKey: string
    apCost: number
    cooldown: number
    range: number
    aoeRadius: number
    power: number
    element: string
    targetRule: string
    surfaceApplied: string
    canUse: boolean
    description: string
}

export type ConsumableSlot = {
    inventoryIndex: number
    name: string
    kind: string
    power: number
    quantity: number
    iconKey: string
}

export type CharSnap = {
    name: string
    characterClass: string
    level: number
    hp: number
    maxHp: number
    physArmor: number
    maxPhysArmor: number
    magicArmor: number
    maxMagicArmor: number
    ap: number
    maxAp: number
    mp: number
    maxMp: number
    elevation: number
    surface: string
    cloud: string
    isActive: boolean
    isDead: boolean
    isEnemy: boolean
    portraitKey: string
    statuses: string[]
    skills: SkillSlot[]
}

export type TurnEntry = {
    name: string
    isActive: boolean
    isEnemy: boolean
    portraitKey: string
}

export type BattleState = {
    phase: string
    round: number
    message: string
    countdown: number
    gold: number
    selectedSkillIndex: number
    muted: boolean
    paused: boolean
    party: CharSnap[]
    enemies: CharSnap[]
    turnOrder: TurnEntry[]
    consumables: ConsumableSlot[]
    log: string[]
}

export type GameSettings = {
    sfxVolume: number
    musicVolume: number
    muted: boolean
    qualityLevel: number
    qualityNames: string[]
    fullscreen: boolean
    resolutionIndex: number
    resolutionLabels?: string[]
    displayMode: number
    msaaLevel: number
    renderScale: number
    vsync: boolean
}

export type HoveredHex = {
    valid: boolean
    q: number
    r: number
    terrain: string
    elevation: number
    surface: string
    cloud: string
    occupantName: string
    isEnemy: boolean
    highGroundHint: string
    comboHint: string
    barrelType: string
}

export type FloatingEntry = {
    id: number
    text: string
    kind: string
    xPct: number
    yPct: number
    bornAt?: number
}
