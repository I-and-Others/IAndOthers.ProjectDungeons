import { useState } from "react"
import { render, View, Text, Button, Image, ScrollView, ScreenProvider } from "onejs-react"
import "onejs:tailwind"
import { bridge, icon, useTownState } from "./bridge"
import { SkillTreePanel } from "./components/SkillTreePanel"
import { CampPanel } from "./components/CampPanel"
import { InnPanel, MarketPanel } from "./components/MarketPanel"
import { SettingsModal } from "./components/SettingsModal"
import { MainMenuOverlay } from "./components/MainMenuOverlay"

type TownTab = "skills" | "camp" | "market" | "inn"

function TownApp() {
    const state = useTownState()
    const [tab, setTab] = useState<TownTab>("skills")
    const [selectedMemberIdx, setSelectedMemberIdx] = useState(0)
    const [settingsOpen, setSettingsOpen] = useState(false)

    if (!state) {
        return (
            <View className="w-full h-full items-center justify-center">
                <View className="bg-slate-950/90 border border-amber-500/40 rounded-xl px-6 py-4">
                    <Text className="text-amber-300 font-bold text-base" text="Hex Heroes — Town Hub" />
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
    const brandLogo = icon("brand.logo")

    return (
        <View className="w-full h-full justify-between p-4">
            {/* Top Bar: Brand Crest + Journey Status + Gold + Settings/Menu + Embark */}
            <View className="flex-row items-center justify-between bg-slate-950/92 border-2 border-amber-500/45 rounded-2xl px-4 py-2" style={{ flexShrink: 0 }}>
                <View className="flex-row items-center">
                    {brandLogo && (
                        <Image sprite={brandLogo} style={{ width: 42, height: 42, marginRight: 10, flexShrink: 0 }} />
                    )}
                    <View className="mr-3">
                        <Text className="text-base font-bold text-amber-300" text="HEX HEROES — SANCTUARY" />
                        <Text className="text-xs text-slate-400" text="Prepare Skills, Gear & Blessings" />
                    </View>

                    {state.lastResult && (
                        <View className={`border rounded-lg px-2.5 py-1 mr-2 ${state.lastVictory ? "bg-emerald-950/80 border-emerald-500/60" : "bg-red-950/80 border-red-500/60"}`}>
                            <Text className={`text-xs font-bold ${state.lastVictory ? "text-emerald-200" : "text-red-200"}`} text={state.lastResult} />
                        </View>
                    )}

                    {state.buffs.length > 0 && (
                        <View className="flex-row items-center">
                            {state.buffs.map((b) => (
                                <View key={b} className="bg-amber-950/90 border border-amber-400/70 rounded px-2 py-0.5 mr-1.5">
                                    <Text className="text-xs font-bold text-amber-200" text={b.replace("_", " ").toUpperCase()} />
                                </View>
                            ))}
                        </View>
                    )}
                </View>

                <View className="flex-row items-center">
                    <View className="bg-slate-900 border border-amber-500/50 rounded-xl px-3 py-1.5 mr-2">
                        <Text className="text-sm font-bold text-amber-300" text={`GOLD: ${state.gold}g`} />
                    </View>
                    <Button
                        className="bg-slate-800 border border-slate-600 rounded-xl px-3 py-2 mr-2"
                        onClick={() => setSettingsOpen(true)}
                    >
                        <Text className="text-xs font-bold text-slate-200" text="Settings" />
                    </Button>
                    <Button
                        className="bg-slate-800 border border-slate-600 rounded-xl px-3 py-2 mr-2"
                        onClick={() => bridge()?.OpenMainMenu()}
                    >
                        <Text className="text-xs font-bold text-slate-200" text="Menu" />
                    </Button>
                    <Button
                        className="bg-amber-600 border-2 border-amber-300 rounded-xl px-4 py-2"
                        style={{ backgroundColor: "#d97706", minWidth: 100 }}
                        onClick={() => bridge()?.StartJourney()}
                    >
                        <Text className="text-xs font-bold text-slate-950" text="Embark" />
                    </Button>
                </View>
            </View>

            {/* Bottom Docked Workspace: Party Roster + Main Tabbed Sanctuary Console */}
            <View className="bg-slate-950/90 border-2 border-amber-500/40 rounded-2xl p-4 mt-auto">
                <View className="flex-row items-center justify-between pb-3 mb-3 border-b border-slate-800">
                    <View className="flex-row items-center">
                        {state.party.map((m, idx) => {
                            const spr = icon(m.portraitKey)
                            const selected = idx === selectedMemberIdx
                            return (
                                <Button
                                    key={m.name}
                                    className={`flex-row items-center rounded-xl px-3 py-1.5 mr-2 border-2 ${selected ? "bg-amber-950/80 border-amber-400" : "bg-slate-900/90 border-slate-700"}`}
                                    onClick={() => setSelectedMemberIdx(idx)}
                                >
                                    <View className="w-8 h-8 rounded-lg bg-slate-950 border border-slate-600 items-center justify-center mr-2 overflow-hidden">
                                        {spr ? (
                                            <Image sprite={spr} className="w-7 h-7" />
                                        ) : (
                                            <Text className="text-xs font-bold text-amber-300" text={m.name.slice(0, 2)} />
                                        )}
                                    </View>
                                    <View>
                                        <Text className={`text-xs font-bold ${selected ? "text-amber-200" : "text-slate-100"}`} text={`${m.name} Lv.${m.level}`} />
                                        <Text className="text-xs text-slate-400" text={`${m.characterClass} | SP:${m.skillPoints} AP:${m.attributePoints}`} />
                                    </View>
                                </Button>
                            )
                        })}
                    </View>

                    <View className="flex-row items-center">
                        {([
                            { id: "skills", label: totalSkillPoints > 0 ? `Skill Tree (${totalSkillPoints} SP)` : "Skill Tree" },
                            { id: "camp", label: "Camp & Gear" },
                            { id: "market", label: "Market" },
                            { id: "inn", label: "Tavern Inn" },
                        ] as { id: TownTab; label: string }[]).map((t) => {
                            const active = tab === t.id
                            return (
                                <Button
                                    key={t.id}
                                    className={`rounded-xl px-4 py-2 mr-2 border ${active ? "bg-amber-600 border-amber-300" : "bg-slate-900 border-slate-700"}`}
                                    onClick={() => setTab(t.id)}
                                >
                                    <Text className={`text-xs font-bold ${active ? "text-slate-950" : "text-slate-200"}`} text={t.label} />
                                </Button>
                            )
                        })}
                    </View>
                </View>

                <ScrollView style={{ height: 350 }}>
                    {tab === "skills" && activeMember && <SkillTreePanel member={activeMember} />}
                    {tab === "camp" && activeMember && <CampPanel member={activeMember} inventory={state.inventory} />}
                    {tab === "market" && <MarketPanel state={state} />}
                    {tab === "inn" && <InnPanel state={state} />}
                </ScrollView>
            </View>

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
