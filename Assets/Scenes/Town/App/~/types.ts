export type ItemInfo = {
    name: string
    quality: string
    qualityColor: string
    iconKey: string
    value: number
    sellValue: number
    kind: string
    modifiers: string
}

export type SkillInfo = {
    id: string
    name: string
    iconKey: string
    apCost: number
    range: number
    description: string
}

export type SkillTreeNodeInfo = {
    nodeId: string
    title: string
    description: string
    branch: string
    tier: number
    prerequisiteId: string
    isPassive: boolean
    skillId: string
    iconKey: string
    unlocked: boolean
    canUnlock: boolean
}

export type MemberInfo = {
    memberIndex: number
    name: string
    characterClass: string
    level: number
    xp: number
    xpToNext: number
    attributePoints: number
    skillPoints: number
    maxEquippedSkills: number
    attributes: number[]
    portraitKey: string
    equipment: (ItemInfo | null)[]
    learnedSkills: SkillInfo[]
    equippedSkills: SkillInfo[]
    skillTree: SkillTreeNodeInfo[]
}

export type TownState = {
    gold: number
    showMainMenu: boolean
    buffs: string[]
    lastResult: string
    lastVictory: boolean
    party: MemberInfo[]
    inventory: ItemInfo[]
    stock: ItemInfo[]
}

export type GameSettings = {
    sfxVolume: number
    musicVolume: number
    muted: boolean
    qualityLevel: number
    qualityNames: string[]
    fullscreen: boolean
    resolutionIndex: number
}

export const ATTR_NAMES = ["STR", "FIN", "INT", "CON", "MEM", "WIT"]
export const SLOT_NAMES = ["Main Hand", "Off Hand", "Head", "Chest", "Feet"]
