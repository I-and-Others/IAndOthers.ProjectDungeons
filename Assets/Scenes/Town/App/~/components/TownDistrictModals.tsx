import { View, Text, Button, Image, ScrollView } from "onejs-react"
import { bridge, icon } from "../bridge"
import { ATTR_NAMES, SLOT_NAMES } from "../types"
import type { ItemInfo, MemberInfo, QuestInfo, TownState } from "../types"

function rarityBadgeBg(quality: string): string {
    switch (quality) {
        case "Legendary": return "#78350f"
        case "Epic": return "#4c1d95"
        case "Rare": return "#1e3a8a"
        default: return "#1e293b"
    }
}

function ModalShell({
    title,
    subtitle,
    accentColor,
    gold,
    onClose,
    children,
}: {
    title: string
    subtitle: string
    accentColor: string
    gold: number
    onClose: () => void
    children: any
}) {
    return (
        <View
            className="absolute inset-0 items-center justify-center"
            style={{ backgroundColor: "rgba(6, 9, 16, 0.78)" }}
        >
            <View
                className="bg-slate-950 rounded-2xl p-5"
                style={{
                    width: 1020,
                    height: 610,
                    borderWidth: 2,
                    borderColor: accentColor,
                    flexShrink: 0,
                }}
            >
                {/* Modal Header */}
                <View
                    className="flex-row items-center justify-between pb-3 mb-3 border-b border-slate-800"
                    style={{ flexShrink: 0 }}
                >
                    <View>
                        <Text className="text-lg font-bold" style={{ color: accentColor }} text={title} />
                        <Text className="text-xs text-slate-400" text={subtitle} />
                    </View>
                    <View className="flex-row items-center">
                        <View
                            className="bg-slate-900 border border-amber-500/60 rounded-xl mr-3"
                            style={{ paddingLeft: 14, paddingRight: 14, paddingTop: 6, paddingBottom: 6 }}
                        >
                            <Text className="text-sm font-bold text-amber-300" text={`GOLD: ${gold}g`} />
                        </View>
                        <Button
                            className="border border-slate-500 rounded-xl items-center justify-center"
                            style={{ backgroundColor: "#1e293b", paddingLeft: 14, paddingRight: 14, paddingTop: 7, paddingBottom: 7 }}
                            onClick={onClose}
                        >
                            <Text className="text-xs font-bold text-slate-100" text="✕ Return to Town" />
                        </Button>
                    </View>
                </View>

                {children}
            </View>
        </View>
    )
}

function HeroStrip({
    party,
    selectedIdx,
    onSelect,
}: {
    party: MemberInfo[]
    selectedIdx: number
    onSelect: (idx: number) => void
}) {
    return (
        <View className="flex-row items-center mb-3" style={{ flexShrink: 0 }}>
            {party.map((m, idx) => {
                const spr = icon(m.portraitKey)
                const active = idx === selectedIdx
                return (
                    <Button
                        key={m.name}
                        className="flex-row items-center rounded-xl mr-2"
                        style={{
                            backgroundColor: active ? "#451a03" : "#0f172a",
                            borderWidth: 2,
                            borderColor: active ? "#f59e0b" : "#334155",
                            paddingLeft: 10,
                            paddingRight: 12,
                            paddingTop: 6,
                            paddingBottom: 6,
                            flexShrink: 0,
                        }}
                        onClick={() => onSelect(idx)}
                    >
                        <View
                            className="rounded-lg bg-slate-950 border border-slate-600 items-center justify-center mr-2 overflow-hidden"
                            style={{ width: 32, height: 32, flexShrink: 0 }}
                        >
                            {spr ? (
                                <Image sprite={spr} style={{ width: 28, height: 28 }} />
                            ) : (
                                <Text className="text-xs font-bold text-amber-300" text={m.name.slice(0, 2)} />
                            )}
                        </View>
                        <View>
                            <Text className={`text-xs font-bold ${active ? "text-amber-200" : "text-slate-100"}`} text={`${m.name} Lv.${m.level}`} />
                            <Text className="text-xs text-slate-400" text={`${m.characterClass} • ATK ${m.attackPower}`} />
                        </View>
                    </Button>
                )
            })}
        </View>
    )
}

/* ==================== 1. BLACKSMITH FORGE MODAL ==================== */

export function BlacksmithModal({
    state,
    selectedMemberIdx,
    onSelectMember,
    onClose,
}: {
    state: TownState
    selectedMemberIdx: number
    onSelectMember: (i: number) => void
    onClose: () => void
}) {
    const member = state.party[selectedMemberIdx] ?? state.party[0]
    return (
        <ModalShell
            title="THE BLACKSMITH FORGE"
            subtitle="Temper equipped Weapons & Armor (+1 to +5) or Reforge their Rarity tier up to Legendary."
            accentColor="#f97316"
            gold={state.gold}
            onClose={onClose}
        >
            <HeroStrip party={state.party} selectedIdx={selectedMemberIdx} onSelect={onSelectMember} />
            <ScrollView style={{ height: 455 }}>
                {member && SLOT_NAMES.map((slotName, slotIdx) => {
                    const item = member.equipment?.[slotIdx] ?? null
                    const spr = item ? icon(item.iconKey) : null
                    const canTemper = item !== null && item.upgradeLevel < 5 && state.gold >= item.forgeCost
                    const canReforge = item !== null && item.reforgeCost > 0 && state.gold >= item.reforgeCost
                    return (
                        <View
                            key={slotName}
                            className="flex-row items-center justify-between bg-slate-900 rounded-xl p-3 mb-2.5"
                            style={{
                                borderWidth: 1,
                                borderColor: item?.qualityColor || "#334155",
                                flexShrink: 0,
                            }}
                        >
                            <View className="flex-row items-center flex-1 mr-3">
                                <View
                                    className="rounded-lg bg-slate-950 items-center justify-center mr-3"
                                    style={{
                                        width: 48,
                                        height: 48,
                                        borderWidth: 2,
                                        borderColor: item?.qualityColor || "#334155",
                                        flexShrink: 0,
                                    }}
                                >
                                    {spr ? (
                                        <Image sprite={spr} style={{ width: 42, height: 42 }} />
                                    ) : (
                                        <Text className="text-xs text-slate-500" text="Empty" />
                                    )}
                                </View>
                                <View className="flex-1">
                                    <View className="flex-row items-center mb-0.5">
                                        <Text className="text-xs text-slate-400 mr-2" text={slotName.toUpperCase()} />
                                        {item && (
                                            <View
                                                className="rounded px-1.5 py-0.5"
                                                style={{ backgroundColor: rarityBadgeBg(item.quality) }}
                                            >
                                                <Text
                                                    className="text-xs font-bold"
                                                    style={{ color: item.qualityColor, fontSize: 10 }}
                                                    text={item.quality.toUpperCase()}
                                                />
                                            </View>
                                        )}
                                    </View>
                                    <Text
                                        className="text-sm font-bold"
                                        style={{ color: item?.qualityColor || "#64748b" }}
                                        text={item ? item.name : "No gear equipped in this slot"}
                                    />
                                    {item && (
                                        <Text
                                            className="text-xs text-slate-300 mt-0.5"
                                            text={`${item.baseStats}${item.modifiers ? `  |  ${item.modifiers}` : ""}`}
                                        />
                                    )}
                                </View>
                            </View>

                            {item && (
                                <View className="flex-row items-center" style={{ flexShrink: 0 }}>
                                    <Button
                                        className="rounded-xl mr-2 items-center justify-center"
                                        style={{
                                            backgroundColor: canTemper ? "#ea580c" : "#1e293b",
                                            borderWidth: 1,
                                            borderColor: canTemper ? "#fdba74" : "#334155",
                                            paddingLeft: 12,
                                            paddingRight: 12,
                                            paddingTop: 8,
                                            paddingBottom: 8,
                                            opacity: item.upgradeLevel >= 5 ? 0.5 : 1,
                                        }}
                                        disabled={!canTemper}
                                        onClick={() => bridge()?.ForgeUpgradeEquipped(member.memberIndex, slotIdx)}
                                    >
                                        <Text
                                            className="text-xs font-bold"
                                            style={{ color: canTemper ? "#fff7ed" : "#64748b" }}
                                            text={item.upgradeLevel >= 5 ? "MAX +5" : `Temper +${item.upgradeLevel + 1} (${item.forgeCost}g)`}
                                        />
                                    </Button>

                                    <Button
                                        className="rounded-xl items-center justify-center"
                                        style={{
                                            backgroundColor: canReforge ? "#7c3aed" : "#1e293b",
                                            borderWidth: 1,
                                            borderColor: canReforge ? "#ddd6fe" : "#334155",
                                            paddingLeft: 12,
                                            paddingRight: 12,
                                            paddingTop: 8,
                                            paddingBottom: 8,
                                            opacity: item.reforgeCost <= 0 ? 0.5 : 1,
                                        }}
                                        disabled={!canReforge}
                                        onClick={() => bridge()?.ForgeReforgeEquipped(member.memberIndex, slotIdx)}
                                    >
                                        <Text
                                            className="text-xs font-bold"
                                            style={{ color: canReforge ? "#ffffff" : "#64748b" }}
                                            text={item.reforgeCost <= 0 ? "LEGENDARY" : `Reforge Rarity (${item.reforgeCost}g)`}
                                        />
                                    </Button>
                                </View>
                            )}
                        </View>
                    )
                })}
            </ScrollView>
        </ModalShell>
    )
}

/* ==================== 2. ARMORY & APOTHECARY SHOP MODAL ==================== */

export function ShopModal({
    mode,
    state,
    onClose,
}: {
    mode: "armory" | "apothecary"
    state: TownState
    onClose: () => void
}) {
    const isArmory = mode === "armory"
    const items: ItemInfo[] = isArmory
        ? (state.armoryStock && state.armoryStock.length > 0 ? state.armoryStock : state.stock)
        : (state.apothecaryStock && state.apothecaryStock.length > 0 ? state.apothecaryStock : [])

    return (
        <ModalShell
            title={isArmory ? "ROYAL ARMORY & WEAPONSMITH" : "APOTHECARY & ARCANE SCRIBE"}
            subtitle={isArmory
                ? "Purchase forged Weapons & Armor with Common, Rare, Epic, and Legendary affixes."
                : "Stock up on Health Potions, Battle Elixirs, and Ancient Skill Scrolls."}
            accentColor={isArmory ? "#38bdf8" : "#10b981"}
            gold={state.gold}
            onClose={onClose}
        >
            <View className="flex-row" style={{ height: 505 }}>
                {/* Left Column: Shop Stock */}
                <View className="flex-1 bg-slate-900/90 border border-slate-700 rounded-xl p-3 mr-3">
                    <View className="flex-row items-center justify-between mb-2.5" style={{ flexShrink: 0 }}>
                        <Text
                            className="text-xs font-bold"
                            style={{ color: isArmory ? "#38bdf8" : "#34d399" }}
                            text={isArmory ? `WEAPONS & ARMOR (${items.length})` : `POTIONS & SCROLLS (${items.length})`}
                        />
                        <Button
                            className="border border-amber-500/60 rounded-lg"
                            style={{ backgroundColor: "#1e293b", paddingLeft: 10, paddingRight: 10, paddingTop: 4, paddingBottom: 4 }}
                            disabled={state.gold < 15}
                            onClick={() => bridge()?.RefreshShop(mode)}
                        >
                            <Text className="text-xs font-bold text-amber-300" text="Restock (15g)" />
                        </Button>
                    </View>

                    <ScrollView style={{ height: 435 }}>
                        {items.length === 0 && (
                            <Text className="text-xs text-slate-400 p-4" text="Sold out! Click Restock (15g) for fresh shipments." />
                        )}
                        {items.map((item, idx) => {
                            const spr = icon(item.iconKey)
                            const canAfford = state.gold >= item.value
                            return (
                                <View
                                    key={`shop-${idx}`}
                                    className="flex-row items-center justify-between bg-slate-950 rounded-xl p-2.5 mb-2"
                                    style={{ borderWidth: 1, borderColor: item.qualityColor || "#334155", flexShrink: 0 }}
                                >
                                    <View className="flex-row items-center flex-1 mr-2">
                                        <View
                                            className="rounded-lg bg-slate-900 items-center justify-center mr-2.5"
                                            style={{ width: 42, height: 42, borderWidth: 1, borderColor: item.qualityColor || "#475569", flexShrink: 0 }}
                                        >
                                            {spr ? (
                                                <Image sprite={spr} style={{ width: 36, height: 36 }} />
                                            ) : (
                                                <Text className="text-xs text-slate-400" text={item.kind.slice(0, 3).toUpperCase()} />
                                            )}
                                        </View>
                                        <View className="flex-1">
                                            <View className="flex-row items-center">
                                                <Text
                                                    className="text-xs font-bold mr-2"
                                                    style={{ color: item.qualityColor || "#f8fafc" }}
                                                    text={item.name}
                                                />
                                                <View className="rounded px-1.5" style={{ backgroundColor: rarityBadgeBg(item.quality) }}>
                                                    <Text style={{ color: item.qualityColor, fontSize: 10 }} text={item.quality} />
                                                </View>
                                            </View>
                                            <Text className="text-xs text-slate-300" text={item.baseStats || item.kind} />
                                            {item.modifiers ? (
                                                <Text className="text-xs text-sky-300" style={{ fontSize: 11 }} text={item.modifiers} />
                                            ) : null}
                                        </View>
                                    </View>
                                    <Button
                                        className="rounded-lg items-center justify-center"
                                        style={{
                                            backgroundColor: canAfford ? "#d97706" : "#1e293b",
                                            borderWidth: 1,
                                            borderColor: canAfford ? "#fde68a" : "#334155",
                                            paddingLeft: 12,
                                            paddingRight: 12,
                                            paddingTop: 7,
                                            paddingBottom: 7,
                                            flexShrink: 0,
                                        }}
                                        disabled={!canAfford}
                                        onClick={() => isArmory ? bridge()?.BuyArmoryItem(idx) : bridge()?.BuyApothecaryItem(idx)}
                                    >
                                        <Text
                                            className="text-xs font-bold"
                                            style={{ color: canAfford ? "#0f172a" : "#64748b" }}
                                            text={`Buy ${item.value}g`}
                                        />
                                    </Button>
                                </View>
                            )
                        })}
                    </ScrollView>
                </View>

                {/* Right Column: Party Bag (Sell) */}
                <View className="bg-slate-900/90 border border-slate-700 rounded-xl p-3" style={{ width: 410 }}>
                    <Text className="text-xs font-bold text-amber-300 mb-2.5" text={`PARTY BAG — SELL LOOT (${state.inventory.length})`} />
                    <ScrollView style={{ height: 435 }}>
                        {state.inventory.length === 0 && (
                            <Text className="text-xs text-slate-400 p-3" text="Your pack is empty. Win battles or complete Quests for loot!" />
                        )}
                        {state.inventory.map((item, idx) => {
                            const spr = icon(item.iconKey)
                            return (
                                <View
                                    key={`bag-${idx}`}
                                    className="flex-row items-center justify-between bg-slate-950 rounded-xl p-2.5 mb-2"
                                    style={{ borderWidth: 1, borderColor: item.qualityColor || "#334155", flexShrink: 0 }}
                                >
                                    <View className="flex-row items-center flex-1 mr-2">
                                        <View
                                            className="rounded bg-slate-900 items-center justify-center mr-2"
                                            style={{ width: 36, height: 36, borderWidth: 1, borderColor: item.qualityColor || "#475569", flexShrink: 0 }}
                                        >
                                            {spr && <Image sprite={spr} style={{ width: 32, height: 32 }} />}
                                        </View>
                                        <View className="flex-1">
                                            <Text className="text-xs font-bold" style={{ color: item.qualityColor || "#f8fafc" }} text={item.name} />
                                            <Text className="text-xs text-slate-400" text={item.baseStats || item.modifiers || item.kind} />
                                        </View>
                                    </View>
                                    <Button
                                        className="rounded-lg border border-amber-500/60"
                                        style={{ backgroundColor: "#1e293b", paddingLeft: 10, paddingRight: 10, paddingTop: 6, paddingBottom: 6, flexShrink: 0 }}
                                        onClick={() => bridge()?.SellItem(idx)}
                                    >
                                        <Text className="text-xs font-bold text-amber-200" text={`+${item.sellValue}g`} />
                                    </Button>
                                </View>
                            )
                        })}
                    </ScrollView>
                </View>
            </View>
        </ModalShell>
    )
}

/* ==================== 3. TAVERN INN MODAL ==================== */

export function TavernModal({
    state,
    onClose,
}: {
    state: TownState
    onClose: () => void
}) {
    const hasWellRested = state.buffs.includes("well_rested")
    const hasIronSkin = state.buffs.includes("iron_skin")

    return (
        <ModalShell
            title="THE GOLDEN HEX TAVERN & INN"
            subtitle="Tend to wounded heroes by the hearth or purchase powerful expedition blessings."
            accentColor="#f59e0b"
            gold={state.gold}
            onClose={onClose}
        >
            <View className="flex-row" style={{ height: 270, flexShrink: 0 }}>
                <View className="flex-1 bg-slate-900 border border-amber-500/45 rounded-2xl p-5 mr-3 justify-between">
                    <View>
                        <Text className="text-base font-bold text-amber-300 mb-2" text="HEARTH REST" />
                        <Text
                            className="text-xs text-slate-300"
                            style={{ whiteSpace: "normal" }}
                            text="Restore every party member's Vitality, Physical Armor, and Magic Armor to 100% before marching onto the next island."
                        />
                    </View>
                    <Button
                        className="rounded-xl items-center justify-center"
                        style={{
                            backgroundColor: state.gold >= 25 ? "#10b981" : "#1e293b",
                            borderWidth: 2,
                            borderColor: state.gold >= 25 ? "#6ee7b7" : "#334155",
                            height: 44,
                        }}
                        disabled={state.gold < 25}
                        onClick={() => bridge()?.HealAtInn()}
                    >
                        <Text className="text-sm font-bold" style={{ color: state.gold >= 25 ? "#064e3b" : "#64748b" }} text="Rest Whole Party (25g)" />
                    </Button>
                </View>

                <View className="flex-1 bg-slate-900 border border-amber-500/45 rounded-2xl p-5 mr-3 justify-between">
                    <View>
                        <Text className="text-base font-bold text-amber-300 mb-2" text="WELL RESTED FEAST" />
                        <Text
                            className="text-xs text-slate-300"
                            style={{ whiteSpace: "normal" }}
                            text="A hearty banquet before battle. All 4 heroes begin the next expedition with +2 Bonus Action Points on Turn 1."
                        />
                    </View>
                    <Button
                        className="rounded-xl items-center justify-center"
                        style={{
                            backgroundColor: hasWellRested ? "#451a03" : state.gold >= 50 ? "#d97706" : "#1e293b",
                            borderWidth: 2,
                            borderColor: hasWellRested ? "#f59e0b" : state.gold >= 50 ? "#fde68a" : "#334155",
                            height: 44,
                        }}
                        disabled={hasWellRested || state.gold < 50}
                        onClick={() => bridge()?.BuyBuff("well_rested")}
                    >
                        <Text
                            className="text-sm font-bold"
                            style={{ color: hasWellRested ? "#fcd34d" : state.gold >= 50 ? "#0f172a" : "#64748b" }}
                            text={hasWellRested ? "BLESSING ACTIVE" : "Buy Feast (50g)"}
                        />
                    </Button>
                </View>

                <View className="flex-1 bg-slate-900 border border-amber-500/45 rounded-2xl p-5 justify-between">
                    <View>
                        <Text className="text-base font-bold text-sky-300 mb-2" text="IRON SKIN ELIXIR" />
                        <Text
                            className="text-xs text-slate-300"
                            style={{ whiteSpace: "normal" }}
                            text="Alchemical brew shared around the table. Grants +15 Physical Armor & +15 Magic Armor to all heroes on the next battle."
                        />
                    </View>
                    <Button
                        className="rounded-xl items-center justify-center"
                        style={{
                            backgroundColor: hasIronSkin ? "#082f49" : state.gold >= 40 ? "#0284c7" : "#1e293b",
                            borderWidth: 2,
                            borderColor: hasIronSkin ? "#38bdf8" : state.gold >= 40 ? "#bae6fd" : "#334155",
                            height: 44,
                        }}
                        disabled={hasIronSkin || state.gold < 40}
                        onClick={() => bridge()?.BuyBuff("iron_skin")}
                    >
                        <Text
                            className="text-sm font-bold"
                            style={{ color: hasIronSkin ? "#7dd3fc" : state.gold >= 40 ? "#ffffff" : "#64748b" }}
                            text={hasIronSkin ? "ELIXIR ACTIVE" : "Buy Elixir (40g)"}
                        />
                    </Button>
                </View>
            </View>

            {/* Party Health Summary inside Tavern */}
            <View className="bg-slate-900/90 border border-slate-800 rounded-xl p-4 mt-4" style={{ flexShrink: 0 }}>
                <Text className="text-xs font-bold text-amber-300 mb-2.5" text="PARTY CONDITION" />
                <View className="flex-row">
                    {state.party.map((m) => (
                        <View key={m.name} className="flex-1 bg-slate-950 border border-slate-800 rounded-xl p-3 mr-2">
                            <Text className="text-sm font-bold text-slate-100" text={m.name} />
                            <Text className="text-xs text-emerald-300 mt-1" text={`HP: ${m.hp} / ${m.maxHp}`} />
                            <Text className="text-xs text-amber-300" text={`PHY: ${m.physArmor}  |  MAG: ${m.magicArmor}`} />
                        </View>
                    ))}
                </View>
            </View>
        </ModalShell>
    )
}

/* ==================== 4. GUILD QUEST BOARD MODAL ==================== */

export function QuestBoardModal({
    state,
    onClose,
}: {
    state: TownState
    onClose: () => void
}) {
    const quests: QuestInfo[] = state.quests || []
    return (
        <ModalShell
            title="SANCTUARY GUILD — QUEST BOARD"
            subtitle="Accept tactical contracts before embarking. Completed bounties grant Gold and guaranteed High-Rarity Equipment."
            accentColor="#a855f7"
            gold={state.gold}
            onClose={onClose}
        >
            <ScrollView style={{ height: 500 }}>
                {quests.map((q) => {
                    const pct = Math.min(100, Math.round((q.progress / Math.max(1, q.targetCount)) * 100))
                    return (
                        <View
                            key={q.id}
                            className="flex-row items-center justify-between bg-slate-900 rounded-xl p-4 mb-3"
                            style={{
                                borderWidth: 2,
                                borderColor: q.claimed ? "#334155" : q.completed && q.accepted ? "#22c55e" : q.accepted ? "#a855f7" : "#475569",
                                opacity: q.claimed ? 0.55 : 1,
                                flexShrink: 0,
                            }}
                        >
                            <View className="flex-1 mr-4">
                                <View className="flex-row items-center mb-1">
                                    <Text className="text-sm font-bold text-slate-100 mr-2" text={q.title} />
                                    <View className="rounded px-2 py-0.5" style={{ backgroundColor: rarityBadgeBg(q.rewardQuality) }}>
                                        <Text className="text-xs font-bold" style={{ color: q.rewardColor, fontSize: 10 }} text={`REWARD: ${q.goldReward}g + ${q.rewardQuality} Gear`} />
                                    </View>
                                </View>
                                <Text className="text-xs text-slate-300 mb-2" style={{ whiteSpace: "normal" }} text={q.description} />
                                <View className="flex-row items-center">
                                    <View className="flex-1 bg-slate-950 rounded-full overflow-hidden border border-slate-700 mr-3" style={{ height: 10 }}>
                                        <View style={{ width: `${pct}%`, height: "100%", backgroundColor: q.completed ? "#22c55e" : "#a855f7" }} />
                                    </View>
                                    <Text className="text-xs font-bold text-slate-200" text={`${q.progress} / ${q.targetCount}`} />
                                </View>
                            </View>

                            <View style={{ flexShrink: 0 }}>
                                {q.claimed ? (
                                    <View className="bg-slate-800 border border-slate-600 rounded-xl" style={{ paddingLeft: 14, paddingRight: 14, paddingTop: 8, paddingBottom: 8 }}>
                                        <Text className="text-xs font-bold text-slate-400" text="CLAIMED" />
                                    </View>
                                ) : q.accepted && q.completed ? (
                                    <Button
                                        className="rounded-xl border-2 border-emerald-300"
                                        style={{ backgroundColor: "#16a34a", paddingLeft: 16, paddingRight: 16, paddingTop: 9, paddingBottom: 9 }}
                                        onClick={() => bridge()?.ClaimQuest(q.id)}
                                    >
                                        <Text className="text-xs font-bold text-white" text="Claim Reward!" />
                                    </Button>
                                ) : q.accepted ? (
                                    <View className="bg-purple-950 border border-purple-400 rounded-xl" style={{ paddingLeft: 14, paddingRight: 14, paddingTop: 8, paddingBottom: 8 }}>
                                        <Text className="text-xs font-bold text-purple-200" text="ACTIVE CONTRACT" />
                                    </View>
                                ) : (
                                    <Button
                                        className="rounded-xl border border-purple-300"
                                        style={{ backgroundColor: "#7e22ce", paddingLeft: 16, paddingRight: 16, paddingTop: 9, paddingBottom: 9 }}
                                        onClick={() => bridge()?.AcceptQuest(q.id)}
                                    >
                                        <Text className="text-xs font-bold text-white" text="Accept Contract" />
                                    </Button>
                                )}
                            </View>
                        </View>
                    )
                })}
            </ScrollView>
        </ModalShell>
    )
}

/* ==================== 5. HERO SHEET, INVENTORY & EQUIPMENT MODAL ==================== */

export function HeroSheetModal({
    state,
    selectedMemberIdx,
    onSelectMember,
    onClose,
}: {
    state: TownState
    selectedMemberIdx: number
    onSelectMember: (i: number) => void
    onClose: () => void
}) {
    const member = state.party[selectedMemberIdx] ?? state.party[0]
    if (!member) return null

    const gearItems = state.inventory
        .map((item, idx) => ({ item, idx }))
        .filter((x) => x.item.kind === "weapon" || x.item.kind === "armor")
    const scrollItems = state.inventory
        .map((item, idx) => ({ item, idx }))
        .filter((x) => x.item.kind === "scroll")
    const potItems = state.inventory
        .map((item, idx) => ({ item, idx }))
        .filter((x) => x.item.kind === "consumable")

    return (
        <ModalShell
            title={`HERO SHEET & EQUIPMENT — ${member.name.toUpperCase()}`}
            subtitle={`Level ${member.level} ${member.characterClass}  •  HP ${member.hp}/${member.maxHp}  •  PHY ${member.physArmor}  •  MAG ${member.magicArmor}  •  ATK ${member.attackPower}  •  CRIT ${member.critPct}%`}
            accentColor="#eab308"
            gold={state.gold}
            onClose={onClose}
        >
            <HeroStrip party={state.party} selectedIdx={selectedMemberIdx} onSelect={onSelectMember} />

            <View className="flex-row" style={{ height: 455 }}>
                {/* Left Column: Paper-Doll Equipment Slots + Attributes */}
                <View className="bg-slate-900 border border-slate-700 rounded-xl p-3 mr-3" style={{ width: 470 }}>
                    <View className="flex-row items-center justify-between mb-2">
                        <Text className="text-xs font-bold text-amber-300" text="ATTRIBUTES" />
                        <Text
                            className={`text-xs font-bold ${member.attributePoints > 0 ? "text-emerald-300" : "text-slate-400"}`}
                            text={`Unspent Points: ${member.attributePoints}`}
                        />
                    </View>

                    <View className="flex-row flex-wrap mb-3" style={{ flexShrink: 0 }}>
                        {ATTR_NAMES.map((label, i) => (
                            <View
                                key={label}
                                className="bg-slate-950 border border-slate-700 rounded-lg px-2.5 py-1.5 flex-row items-center justify-between mr-1.5 mb-1.5"
                                style={{ width: 138, flexShrink: 0 }}
                            >
                                <Text className="text-xs text-slate-400" text={label} />
                                <View className="flex-row items-center">
                                    <Text className="text-sm font-bold text-slate-100 mr-1.5" text={`${member.attributes[i] ?? 10}`} />
                                    {member.attributePoints > 0 && (
                                        <Button
                                            className="rounded px-1.5"
                                            style={{ backgroundColor: "#10b981" }}
                                            onClick={() => bridge()?.SpendAttributePoint(member.memberIndex, i)}
                                        >
                                            <Text className="text-xs font-bold text-slate-950" text="+" />
                                        </Button>
                                    )}
                                </View>
                            </View>
                        ))}
                    </View>

                    <Text className="text-xs font-bold text-amber-300 mb-1.5" text="EQUIPPED GEAR (BASIC → LEGENDARY)" />
                    <ScrollView style={{ height: 315 }}>
                        {SLOT_NAMES.map((slotName, slotIdx) => {
                            const eq = member.equipment?.[slotIdx] ?? null
                            const spr = eq ? icon(eq.iconKey) : null
                            return (
                                <View
                                    key={slotName}
                                    className="flex-row items-center justify-between bg-slate-950 rounded-xl px-2.5 py-1.5 mb-1"
                                    style={{ borderWidth: 1, borderColor: eq?.qualityColor || "#334155", flexShrink: 0 }}
                                >
                                    <View className="flex-row items-center flex-1 mr-2">
                                        <View
                                            className="rounded-lg bg-slate-900 items-center justify-center mr-2.5"
                                            style={{ width: 38, height: 38, borderWidth: 1, borderColor: eq?.qualityColor || "#475569", flexShrink: 0 }}
                                        >
                                            {spr ? (
                                                <Image sprite={spr} style={{ width: 34, height: 34 }} />
                                            ) : (
                                                <Text className="text-xs text-slate-600" text="-" />
                                            )}
                                        </View>
                                        <View className="flex-1">
                                            <Text className="text-xs text-slate-400" style={{ fontSize: 10 }} text={slotName.toUpperCase()} />
                                            <Text
                                                className="text-xs font-bold"
                                                style={{ color: eq?.qualityColor || "#64748b" }}
                                                text={eq ? eq.name : "Empty Slot"}
                                            />
                                            {eq && (
                                                <Text className="text-xs text-slate-300" style={{ fontSize: 10 }} text={`${eq.baseStats}${eq.modifiers ? ` • ${eq.modifiers}` : ""}`} />
                                            )}
                                        </View>
                                    </View>
                                    {eq && (
                                        <Button
                                            className="rounded-lg border border-slate-600"
                                            style={{ backgroundColor: "#1e293b", paddingLeft: 8, paddingRight: 8, paddingTop: 4, paddingBottom: 4, flexShrink: 0 }}
                                            onClick={() => bridge()?.UnequipItem(member.memberIndex, slotIdx)}
                                        >
                                            <Text className="text-xs text-slate-200" text="Unequip" />
                                        </Button>
                                    )}
                                </View>
                            )
                        })}
                    </ScrollView>
                </View>

                {/* Right Column: Party Inventory Bag + Skill Loadout */}
                <View className="flex-1 bg-slate-900 border border-slate-700 rounded-xl p-3">
                    <Text className="text-xs font-bold text-amber-300 mb-2" text={`PARTY INVENTORY — EQUIP GEAR & SCROLLS (${state.inventory.length})`} />
                    <ScrollView style={{ height: 225 }} className="mb-3">
                        {state.inventory.length === 0 && (
                            <Text className="text-xs text-slate-400 p-2" text="Bag is empty. Visit the Armory, Apothecary, or Quest Board!" />
                        )}
                        {gearItems.map(({ item, idx }) => {
                            const spr = icon(item.iconKey)
                            return (
                                <View
                                    key={`g-${idx}`}
                                    className="flex-row items-center justify-between bg-slate-950 rounded-xl px-2.5 py-2 mb-1.5"
                                    style={{ borderWidth: 1, borderColor: item.qualityColor || "#334155", flexShrink: 0 }}
                                >
                                    <View className="flex-row items-center flex-1 mr-2">
                                        <View className="rounded bg-slate-900 items-center justify-center mr-2" style={{ width: 34, height: 34, flexShrink: 0 }}>
                                            {spr && <Image sprite={spr} style={{ width: 30, height: 30 }} />}
                                        </View>
                                        <View className="flex-1">
                                            <Text className="text-xs font-bold" style={{ color: item.qualityColor }} text={item.name} />
                                            <Text className="text-xs text-slate-400" style={{ fontSize: 10 }} text={`${item.slotName} • ${item.baseStats}${item.modifiers ? ` • ${item.modifiers}` : ""}`} />
                                        </View>
                                    </View>
                                    <Button
                                        className="rounded-lg border border-sky-400"
                                        style={{ backgroundColor: "#0369a1", paddingLeft: 10, paddingRight: 10, paddingTop: 5, paddingBottom: 5, flexShrink: 0 }}
                                        onClick={() => bridge()?.EquipItem(member.memberIndex, idx)}
                                    >
                                        <Text className="text-xs font-bold text-white" text="Equip" />
                                    </Button>
                                </View>
                            )
                        })}
                        {scrollItems.map(({ item, idx }) => (
                            <View
                                key={`s-${idx}`}
                                className="flex-row items-center justify-between bg-slate-950 border border-purple-700 rounded-xl px-2.5 py-2 mb-1.5"
                                style={{ flexShrink: 0 }}
                            >
                                <View className="flex-1 mr-2">
                                    <Text className="text-xs font-bold text-purple-300" text={item.name} />
                                    <Text className="text-xs text-slate-400" text={item.baseStats || "Teaches class skill"} />
                                </View>
                                <Button
                                    className="rounded-lg border border-purple-400"
                                    style={{ backgroundColor: "#6d28d9", paddingLeft: 10, paddingRight: 10, paddingTop: 5, paddingBottom: 5, flexShrink: 0 }}
                                    onClick={() => bridge()?.UseScroll(member.memberIndex, idx)}
                                >
                                    <Text className="text-xs font-bold text-white" text="Learn" />
                                </Button>
                            </View>
                        ))}
                        {potItems.map(({ item, idx }) => (
                            <View
                                key={`p-${idx}`}
                                className="flex-row items-center justify-between bg-slate-950 border border-emerald-800 rounded-xl px-2.5 py-2 mb-1.5"
                                style={{ flexShrink: 0 }}
                            >
                                <View className="flex-1 mr-2">
                                    <Text className="text-xs font-bold text-emerald-300" text={item.name} />
                                    <Text className="text-xs text-slate-400" text={`${item.baseStats} • Usable in Battle Dock`} />
                                </View>
                                <Text className="text-xs text-emerald-400" text="Ready" />
                            </View>
                        ))}
                    </ScrollView>

                    <Text className="text-xs font-bold text-amber-300 mb-1.5" text={`SKILL LOADOUT (${member.equippedSkills.length}/${member.maxEquippedSkills})`} />
                    <ScrollView style={{ height: 155 }}>
                        {member.learnedSkills.map((sk, idx) => {
                            const eqIdx = member.equippedSkills.findIndex((e) => e.id === sk.id)
                            const isEq = eqIdx >= 0
                            const spr = icon(sk.iconKey)
                            return (
                                <View
                                    key={`${sk.id}-${idx}`}
                                    className={`flex-row items-center justify-between rounded-lg px-2.5 py-1.5 mb-1.5 border ${isEq ? "bg-amber-950/60 border-amber-500/70" : "bg-slate-950 border-slate-800"}`}
                                    style={{ flexShrink: 0 }}
                                >
                                    <View className="flex-row items-center flex-1 mr-2">
                                        <View className="rounded bg-slate-900 items-center justify-center mr-2" style={{ width: 28, height: 28, flexShrink: 0 }}>
                                            {spr && <Image sprite={spr} style={{ width: 24, height: 24 }} />}
                                        </View>
                                        <Text className="text-xs font-bold text-slate-100" text={`${sk.name} (${sk.apCost} AP, R${sk.range})`} />
                                    </View>
                                    {isEq ? (
                                        <Button
                                            className="rounded border border-amber-500/60"
                                            style={{ backgroundColor: "#1e293b", paddingLeft: 8, paddingRight: 8, paddingTop: 3, paddingBottom: 3 }}
                                            onClick={() => bridge()?.UnequipSkill(member.memberIndex, eqIdx)}
                                        >
                                            <Text className="text-xs text-amber-200" text="Unequip" />
                                        </Button>
                                    ) : (
                                        <Button
                                            className="rounded border border-emerald-400"
                                            style={{ backgroundColor: "#047857", paddingLeft: 8, paddingRight: 8, paddingTop: 3, paddingBottom: 3 }}
                                            disabled={member.equippedSkills.length >= member.maxEquippedSkills}
                                            onClick={() => bridge()?.EquipSkill(member.memberIndex, idx)}
                                        >
                                            <Text className="text-xs font-bold text-white" text="Equip" />
                                        </Button>
                                    )}
                                </View>
                            )
                        })}
                    </ScrollView>
                </View>
            </View>
        </ModalShell>
    )
}
