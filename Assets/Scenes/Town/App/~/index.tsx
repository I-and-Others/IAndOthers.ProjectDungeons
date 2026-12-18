import { useState } from "react"
import { render, View, Text, Button, Image, ScrollView, ScreenProvider } from "onejs-react"
import "onejs:tailwind"
import { bridge, icon, useTownState } from "./bridge"
import { SkillTreePanel } from "./components/SkillTreePanel"
import { SettingsModal } from "./components/SettingsModal"
import { MainMenuOverlay } from "./components/MainMenuOverlay"
import {
    BlacksmithModal,
    HeroSheetModal,
    QuestBoardModal,
    ShopModal,
    TavernModal,
} from "./components/TownDistrictModals"

type BuildingModal = "none" | "tavern" | "blacksmith" | "armory" | "apothecary" | "quests" | "skills" | "hero"

function TownApp() {
    const state = useTownState()
    const [activeModal, setActiveModal] = useState<BuildingModal>("none")
    const [selectedMemberIdx, setSelectedMemberIdx] = useState(0)
    const [settingsOpen, setSettingsOpen] = useState(false)

    if (!state) {
        return (
            <View className="w-full h-full items-center justify-center">
                <View className="bg-slate-950/90 border border-amber-500/40 rounded-xl px-6 py-4">
                    <Text className="text-amber-300 font-bold text-base" text="HEX HEROES — SANCTUARY" />
                    <Text className="text-slate-400 text-xs mt-1" text="Press Play to manage your party and embark." />
                </View>
            </View>
        )
    }

    if (state.showMainMenu) {
        return (
            <View className="w-full h-full">
                <MainMenuOverlay state={state} onOpenSettings={() => setSettingsOpen(true)} />
                {settingsOpen && <SettingsModal onClose={() => setSettingsOpen(false)} />}
            </View>
        )
    }

    const activeMember = state.party[selectedMemberIdx] ?? state.party[0] ?? null
    const totalSkillPoints = state.party.reduce((acc, m) => acc + (m.skillPoints || 0), 0)
    const readyQuests = (state.quests || []).filter((q) => q.accepted && q.completed && !q.claimed).length
    const activeQuest = (state.quests || []).find((q) => q.accepted && !q.claimed) ?? null
    const brandLogo = icon("brand.logo")

    const districts: { id: BuildingModal; title: string; subtitle: string; accent: string; badge?: string }[] = [
        { id: "tavern", title: "TAVERN & INN", subtitle: "Rest Party & Journey Blessings", accent: "#f59e0b", badge: state.buffs.length > 0 ? `${state.buffs.length} Buff` : undefined },
        { id: "blacksmith", title: "BLACKSMITH FORGE", subtitle: "Temper +1..+5 & Reforge Rarity", accent: "#f97316" },
        { id: "armory", title: "ROYAL ARMORY", subtitle: "Buy Rare & Epic Weapons / Armor", accent: "#38bdf8" },
        { id: "apothecary", title: "APOTHECARY", subtitle: "Potions, Elixirs & Skill Scrolls", accent: "#10b981" },
        { id: "quests", title: "GUILD QUEST BOARD", subtitle: "Contracts, Bounties & Loot", accent: "#a855f7", badge: readyQuests > 0 ? `${readyQuests} CLAIM!` : undefined },
        { id: "skills", title: "TRAINING GROUNDS", subtitle: "Hero Class Skill Trees", accent: "#ef4444", badge: totalSkillPoints > 0 ? `${totalSkillPoints} SP` : undefined },
    ]

    return (
        <View className="w-full h-full justify-between p-4" pickingMode="Ignore">
            {/* TOP BAR: Darkest Dungeon Estate Crest (Left) + Result/Buffs */}
            <View className="flex-row items-start justify-between" pickingMode="Ignore">
                <View
                    className="flex-row items-center bg-slate-950/92 border-2 border-amber-500/60 rounded-2xl px-4 py-2"
                    style={{ flexShrink: 0 }}
                >
                    {brandLogo && <Image sprite={brandLogo} style={{ width: 46, height: 46, marginRight: 10, flexShrink: 0 }} />}
                    <View className="mr-3">
                        <Text className="text-base font-bold text-amber-300" text="HEX HEROES — SANCTUARY" />
                        <Text className="text-xs text-slate-400" text="Visit Town Districts, Forge Gear & Embark" />
                    </View>

                    {state.lastResult ? (
                        <View
                            className={`border rounded-lg px-2.5 py-1 mr-2 ${state.lastVictory ? "bg-emerald-950/90 border-emerald-500/70" : "bg-red-950/90 border-red-500/70"}`}
                        >
                            <Text className={`text-xs font-bold ${state.lastVictory ? "text-emerald-200" : "text-red-200"}`} text={state.lastResult} />
                        </View>
                    ) : null}

                    {state.buffs.map((b) => (
                        <View key={b} className="bg-amber-950 border border-amber-400 rounded px-2 py-0.5 mr-1.5">
                            <Text className="text-xs font-bold text-amber-200" text={b.replace("_", " ").toUpperCase()} />
                        </View>
                    ))}
                </View>

                <View className="flex-row items-center">
                    <Button
                        className="border border-slate-500 rounded-xl mr-2 items-center justify-center"
                        style={{ backgroundColor: "rgba(15, 23, 42, 0.92)", paddingLeft: 12, paddingRight: 12, paddingTop: 8, paddingBottom: 8 }}
                        onClick={() => setSettingsOpen(true)}
                    >
                        <Text className="text-xs font-bold text-slate-100" text="Settings" />
                    </Button>
                    <Button
                        className="border border-slate-500 rounded-xl items-center justify-center"
                        style={{ backgroundColor: "rgba(15, 23, 42, 0.92)", paddingLeft: 12, paddingRight: 12, paddingTop: 8, paddingBottom: 8 }}
                        onClick={() => bridge()?.OpenMainMenu()}
                    >
                        <Text className="text-xs font-bold text-slate-100" text="Main Menu" />
                    </Button>
                </View>
            </View>

            {/* MIDDLE ROW: Left Sanctuary Districts Column + Open Scenic 3D Town + Right Darkest Dungeon Party Roster */}
            <View className="flex-row items-center justify-between flex-1 my-3" pickingMode="Ignore">
                {/* Left Column: Town Buildings (Swords & Sandals / Darkest Dungeon Destinations) */}
                <View style={{ width: 252 }}>
                    {districts.map((d) => (
                        <Button
                            key={d.id}
                            className="flex-row items-center justify-between rounded-xl mb-2"
                            style={{
                                backgroundColor: "rgba(9, 13, 24, 0.90)",
                                borderWidth: 2,
                                borderColor: d.accent,
                                paddingLeft: 14,
                                paddingRight: 12,
                                paddingTop: 10,
                                paddingBottom: 10,
                                flexShrink: 0,
                            }}
                            onClick={() => setActiveModal(d.id)}
                        >
                            <View className="items-start flex-1">
                                <Text className="text-xs font-bold" style={{ color: d.accent }} text={d.title} />
                                <Text className="text-xs text-slate-300" style={{ fontSize: 10 }} text={d.subtitle} />
                            </View>
                            {d.badge ? (
                                <View
                                    className="rounded-lg px-2 py-0.5 ml-2"
                                    style={{ backgroundColor: d.accent }}
                                >
                                    <Text className="text-xs font-bold text-slate-950" style={{ fontSize: 10 }} text={d.badge} />
                                </View>
                            ) : (
                                <Text className="text-sm font-bold text-slate-400 ml-2" text="›" />
                            )}
                        </Button>
                    ))}
                </View>

                {/* Right Column: Darkest Dungeon Vertical Hero Roster Sidebar (Click any Hero for Equipment & Inventory) */}
                <View
                    className="bg-slate-950/92 border-2 border-amber-500/50 rounded-2xl p-3"
                    style={{ width: 278 }}
                >
                    <View className="flex-row items-center justify-between mb-2 pb-1.5 border-b border-slate-800">
                        <Text className="text-xs font-bold text-amber-300" text="PARTY ROSTER" />
                        <Text className="text-xs text-slate-400" style={{ fontSize: 10 }} text="Click hero for Gear" />
                    </View>

                    {state.party.map((m, idx) => {
                        const spr = icon(m.portraitKey)
                        const hpPct = Math.min(100, Math.round((m.hp / Math.max(1, m.maxHp)) * 100))
                        const eqCount = (m.equipment || []).filter((x) => x !== null).length
                        const bestColor = (m.equipment || []).reduce((acc, it) => {
                            if (!it) return acc
                            if (it.quality === "Legendary") return "#f59e0b"
                            if (it.quality === "Epic" && acc !== "#f59e0b") return "#a855f7"
                            if (it.quality === "Rare" && acc !== "#f59e0b" && acc !== "#a855f7") return "#3b82f6"
                            return acc
                        }, "#94a3b8")

                        return (
                            <Button
                                key={m.name}
                                className="rounded-xl mb-2 p-2.5"
                                style={{
                                    backgroundColor: "#0f172a",
                                    borderWidth: 1,
                                    borderColor: idx === selectedMemberIdx ? "#f59e0b" : "#334155",
                                    flexShrink: 0,
                                }}
                                onClick={() => {
                                    setSelectedMemberIdx(idx)
                                    setActiveModal("hero")
                                }}
                            >
                                <View className="flex-row items-center w-full">
                                    <View
                                        className="rounded-lg bg-slate-950 items-center justify-center mr-2.5 overflow-hidden"
                                        style={{ width: 44, height: 44, borderWidth: 2, borderColor: bestColor, flexShrink: 0 }}
                                    >
                                        {spr ? (
                                            <Image sprite={spr} style={{ width: 40, height: 40 }} />
                                        ) : (
                                            <Text className="text-xs font-bold text-amber-300" text={m.name.slice(0, 2)} />
                                        )}
                                    </View>
                                    <View className="flex-1 items-start">
                                        <View className="flex-row items-center justify-between w-full">
                                            <Text className="text-xs font-bold text-slate-100" text={`${m.name} Lv.${m.level}`} />
                                            <Text className="text-xs font-bold text-amber-300" style={{ fontSize: 10 }} text={`ATK ${m.attackPower}`} />
                                        </View>
                                        <Text className="text-xs text-slate-400" style={{ fontSize: 10 }} text={`${m.characterClass} • Gear ${eqCount}/5 • SP:${m.skillPoints}`} />
                                        <View className="w-full bg-slate-950 rounded-full overflow-hidden mt-1" style={{ height: 6 }}>
                                            <View style={{ width: `${hpPct}%`, height: "100%", backgroundColor: "#ef4444" }} />
                                        </View>
                                        <Text className="text-xs text-slate-300 mt-0.5" style={{ fontSize: 10 }} text={`HP ${m.hp}/${m.maxHp}  •  PHY ${m.physArmor}  •  MAG ${m.magicArmor}`} />
                                    </View>
                                </View>
                            </Button>
                        )
                    })}
                </View>
            </View>

            {/* BOTTOM DARKEST DUNGEON EXPEDITION BAR */}
            <View
                className="flex-row items-center justify-between bg-slate-950/94 border-2 border-amber-500/55 rounded-2xl px-5 py-2.5"
                style={{ flexShrink: 0 }}
            >
                {/* Treasury & Active Contract */}
                <View className="flex-row items-center" style={{ width: 430 }}>
                    <View
                        className="bg-slate-900 border border-amber-500/70 rounded-xl mr-3 flex-row items-center"
                        style={{ paddingLeft: 14, paddingRight: 14, paddingTop: 7, paddingBottom: 7, flexShrink: 0 }}
                    >
                        <Text className="text-sm font-bold text-amber-300" text={`GOLD: ${state.gold}g`} />
                    </View>
                    {activeQuest && (
                        <Button
                            className="bg-purple-950/80 border border-purple-500/60 rounded-xl"
                            style={{ paddingLeft: 10, paddingRight: 10, paddingTop: 6, paddingBottom: 6 }}
                            onClick={() => setActiveModal("quests")}
                        >
                            <Text
                                className="text-xs font-bold text-purple-200"
                                text={activeQuest.completed ? `★ Claim: ${activeQuest.title}` : `Quest: ${activeQuest.title} (${activeQuest.progress}/${activeQuest.targetCount})`}
                            />
                        </Button>
                    )}
                </View>

                {/* HEROIC CENTERED EMBARK BUTTON */}
                <Button
                    className="rounded-xl border-2 border-amber-300 items-center justify-center"
                    style={{ backgroundColor: "#b91c1c", width: 290, height: 46, flexShrink: 0 }}
                    onClick={() => bridge()?.StartJourney()}
                >
                    <Text className="text-sm font-bold text-amber-100" text="⚔  EMBARK ON EXPEDITION  ⚔" />
                </Button>

                {/* Quick Utility Buttons */}
                <View className="flex-row items-center justify-end" style={{ width: 360 }}>
                    <Button
                        className="border border-amber-500/60 rounded-xl mr-2"
                        style={{ backgroundColor: "#1e293b", paddingLeft: 14, paddingRight: 14, paddingTop: 8, paddingBottom: 8 }}
                        onClick={() => setActiveModal("hero")}
                    >
                        <Text className="text-xs font-bold text-amber-200" text={`Inventory (${state.inventory.length})`} />
                    </Button>
                    <Button
                        className="border border-orange-500/60 rounded-xl"
                        style={{ backgroundColor: "#1e293b", paddingLeft: 14, paddingRight: 14, paddingTop: 8, paddingBottom: 8 }}
                        onClick={() => setActiveModal("blacksmith")}
                    >
                        <Text className="text-xs font-bold text-orange-300" text="Forge" />
                    </Button>
                </View>
            </View>

            {/* BUILDING MODALS */}
            {activeModal === "tavern" && (
                <TavernModal state={state} onClose={() => setActiveModal("none")} />
            )}
            {activeModal === "blacksmith" && (
                <BlacksmithModal
                    state={state}
                    selectedMemberIdx={selectedMemberIdx}
                    onSelectMember={setSelectedMemberIdx}
                    onClose={() => setActiveModal("none")}
                />
            )}
            {(activeModal === "armory" || activeModal === "apothecary") && (
                <ShopModal mode={activeModal} state={state} onClose={() => setActiveModal("none")} />
            )}
            {activeModal === "quests" && (
                <QuestBoardModal state={state} onClose={() => setActiveModal("none")} />
            )}
            {activeModal === "hero" && (
                <HeroSheetModal
                    state={state}
                    selectedMemberIdx={selectedMemberIdx}
                    onSelectMember={setSelectedMemberIdx}
                    onClose={() => setActiveModal("none")}
                />
            )}
            {activeModal === "skills" && activeMember && (
                <View
                    className="absolute inset-0 items-center justify-center"
                    style={{ backgroundColor: "rgba(6, 9, 16, 0.78)" }}
                >
                    <View
                        className="bg-slate-950 border-2 border-red-500/80 rounded-2xl p-5"
                        style={{ width: 1020, height: 610, flexShrink: 0 }}
                    >
                        <View className="flex-row items-center justify-between pb-3 mb-3 border-b border-slate-800" style={{ flexShrink: 0 }}>
                            <View>
                                <Text className="text-lg font-bold text-red-400" text="TRAINING GROUNDS — SKILL TREES" />
                                <Text className="text-xs text-slate-400" text="Unlock class specializations, passive masteries, and combat skills." />
                            </View>
                            <Button
                                className="border border-slate-500 rounded-xl"
                                style={{ backgroundColor: "#1e293b", paddingLeft: 14, paddingRight: 14, paddingTop: 7, paddingBottom: 7 }}
                                onClick={() => setActiveModal("none")}
                            >
                                <Text className="text-xs font-bold text-slate-100" text="✕ Return to Town" />
                            </Button>
                        </View>
                        <View className="flex-row mb-3" style={{ flexShrink: 0 }}>
                            {state.party.map((m, idx) => (
                                <Button
                                    key={m.name}
                                    className="rounded-xl mr-2"
                                    style={{
                                        backgroundColor: idx === selectedMemberIdx ? "#451a03" : "#0f172a",
                                        borderWidth: 2,
                                        borderColor: idx === selectedMemberIdx ? "#f59e0b" : "#334155",
                                        paddingLeft: 12,
                                        paddingRight: 12,
                                        paddingTop: 6,
                                        paddingBottom: 6,
                                    }}
                                    onClick={() => setSelectedMemberIdx(idx)}
                                >
                                    <Text className="text-xs font-bold text-slate-100" text={`${m.name} (${m.skillPoints} SP)`} />
                                </Button>
                            ))}
                        </View>
                        <ScrollView style={{ height: 450 }}>
                            <SkillTreePanel member={activeMember} />
                        </ScrollView>
                    </View>
                </View>
            )}

            {settingsOpen && <SettingsModal onClose={() => setSettingsOpen(false)} />}
        </View>
    )
}

render(
    <ScreenProvider>
        <TownApp />
    </ScreenProvider>,
    __root
)

export function onPlay() { }
export function onStop() { }
