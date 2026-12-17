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
    const logoSprite = icon("brand.logo")

    return (
        <View className="w-full h-full items-center justify-center p-6">
            <View
                className="bg-slate-950/92 border-2 border-amber-400/80 rounded-2xl px-7 py-5 items-center"
                style={{ width: 410 }}
            >
                {/* Transparent Hero Crest Game Logo */}
                {logoSprite ? (
                    <Image
                        sprite={logoSprite}
                        style={{ width: 196, height: 196, marginBottom: 4, flexShrink: 0 }}
                    />
                ) : (
                    <View className="items-center mb-2">
                        <Text className="text-xs font-bold text-amber-400 mb-1" text="TACTICAL ELEMENTAL RPG" />
                        <Text className="text-2xl font-bold text-amber-200 mb-1" text="HEX HEROES" />
                    </View>
                )}

                <Text
                    className="text-xs text-slate-300 text-center mb-3"
                    text="Procedural WFC Elevation • Elemental Combos • Party Mastery"
                />

                {/* Hero Roster Crest Preview */}
                <View className="flex-row items-center justify-center mb-4">
                    {state.party.map((m) => {
                        const spr = icon(m.portraitKey)
                        return (
                            <View key={m.name} className="items-center mx-2">
                                <View
                                    className="rounded-xl bg-slate-900 border-2 border-amber-500/65 items-center justify-center overflow-hidden"
                                    style={{ width: 48, height: 48 }}
                                >
                                    {spr ? (
                                        <Image sprite={spr} style={{ width: 44, height: 44 }} />
                                    ) : (
                                        <Text className="text-xs font-bold text-amber-300" text={m.name.slice(0, 2)} />
                                    )}
                                </View>
                                <Text className="text-xs text-slate-200 mt-1" text={m.name} />
                            </View>
                        )
                    })}
                </View>

                <Button
                    className="w-full border-2 border-amber-300 rounded-xl mb-2.5 items-center justify-center"
                    style={{ backgroundColor: "#d97706", height: 42, flexShrink: 0 }}
                    onClick={() => bridge()?.EnterSanctuary()}
                >
                    <Text className="text-sm font-bold text-slate-950" text="ENTER SANCTUARY HUB" />
                </Button>

                <Button
                    className="w-full border-2 border-emerald-400 rounded-xl mb-2.5 items-center justify-center"
                    style={{ backgroundColor: "#047857", height: 38, flexShrink: 0 }}
                    onClick={() => bridge()?.StartJourney()}
                >
                    <Text className="text-xs font-bold text-white" text="QUICK BATTLE (NEW WFC MAP)" />
                </Button>

                <Button
                    className="w-full border border-slate-600 rounded-xl mb-2.5 items-center justify-center"
                    style={{ backgroundColor: "#1e293b", height: 36, flexShrink: 0 }}
                    onClick={onOpenSettings}
                >
                    <Text className="text-xs font-bold text-slate-100" text="SETTINGS & CONTROLS" />
                </Button>

                <Button
                    className="w-full border border-red-800/80 rounded-xl items-center justify-center"
                    style={{ backgroundColor: "#1c1917", height: 34, flexShrink: 0 }}
                    onClick={() => bridge()?.QuitGame()}
                >
                    <Text className="text-xs font-bold text-red-200" text="QUIT TO DESKTOP" />
                </Button>
            </View>
        </View>
    )
}
