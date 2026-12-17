import { View, Text, Button, Image } from "onejs-react"
import { bridge, icon } from "../bridge"
import type { TownState } from "../types"

export function MainMenuOverlay({
    state,
    onOpenSettings,
}: {
    state: TownState
    onOpenSettings: () => void
}) {
    return (
        <View className="w-full h-full items-center justify-center p-6">
            <View className="w-96 bg-slate-950/92 border-2 border-amber-400 rounded-2xl p-6 items-center">
                <Text className="text-xs font-bold text-amber-400 mb-1" text="TACTICAL ELEMENTAL RPG" />
                <Text className="text-2xl font-bold text-amber-200 mb-1" text="HEX HEROES" />
                <Text className="text-xs text-slate-300 text-center mb-4" text="Procedural WFC Elevation, Elemental Surface Combos & Party Mastery" />

                {/* Hero Crest Preview */}
                <View className="flex-row items-center justify-center mb-5">
                    {state.party.map((m) => {
                        const spr = icon(m.portraitKey)
                        return (
                            <View key={m.name} className="items-center mx-1.5">
                                <View className="w-12 h-12 rounded-xl bg-slate-900 border-2 border-amber-500/60 items-center justify-center overflow-hidden">
                                    {spr ? (
                                        <Image sprite={spr} className="w-11 h-11" />
                                    ) : (
                                        <Text className="text-xs font-bold text-amber-300" text={m.name.slice(0, 2)} />
                                    )}
                                </View>
                                <Text className="text-xs text-slate-300 mt-1" text={m.name} />
                            </View>
                        )
                    })}
                </View>

                <Button
                    className="w-full bg-amber-600 border-2 border-amber-300 rounded-xl py-3 mb-2.5"
                    style={{ backgroundColor: "#d97706" }}
                    onClick={() => bridge()?.EnterSanctuary()}
                >
                    <Text className="text-sm font-bold text-slate-950" text="ENTER SANCTUARY HUB" />
                </Button>

                <Button
                    className="w-full bg-emerald-700 border-2 border-emerald-400 rounded-xl py-2.5 mb-2.5"
                    onClick={() => bridge()?.StartJourney()}
                >
                    <Text className="text-xs font-bold text-white" text="QUICK BATTLE (NEW WFC MAP)" />
                </Button>

                <Button
                    className="w-full bg-slate-800 border border-slate-600 rounded-xl py-2.5 mb-2.5"
                    onClick={onOpenSettings}
                >
                    <Text className="text-xs font-bold text-slate-100" text="SETTINGS & CONTROLS" />
                </Button>

                <Button
                    className="w-full bg-stone-900 border border-red-800/70 rounded-xl py-2"
                    onClick={() => bridge()?.QuitGame()}
                >
                    <Text className="text-xs font-bold text-red-200" text="QUIT TO DESKTOP" />
                </Button>
            </View>
        </View>
    )
}
