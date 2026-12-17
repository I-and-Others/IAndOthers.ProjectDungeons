import { View, Text, Button, Image, ScrollView } from "onejs-react"
import { bridge, icon } from "../bridge"
import type { TownState } from "../types"

export function MarketPanel({ state }: { state: TownState }) {
    return (
        <View className="flex-row flex-1">
            {/* Merchant Stock */}
            <View className="flex-1 bg-slate-900/85 border border-amber-500/35 rounded-xl p-3 mr-3">
                <Text className="text-xs font-bold text-amber-300 mb-2" text={`MERCHANT WARES (${state.stock.length})`} />
                <ScrollView className="flex-1 max-h-80">
                    {state.stock.map((item, idx) => {
                        const spr = icon(item.iconKey)
                        const canAfford = state.gold >= item.value
                        return (
                            <View
                                key={`stock-${idx}`}
                                className="flex-row items-center justify-between bg-slate-950/90 border border-slate-800 rounded-lg px-2.5 py-2 mb-1.5"
                            >
                                <View className="flex-row items-center flex-1 mr-2">
                                    <View className="w-9 h-9 rounded bg-slate-900 border border-slate-700 items-center justify-center mr-2.5">
                                        {spr && <Image sprite={spr} className="w-8 h-8" />}
                                    </View>
                                    <View className="flex-1">
                                        <Text
                                            className="text-xs font-bold text-slate-100"
                                            style={item.qualityColor ? { color: item.qualityColor } : undefined}
                                            text={item.name}
                                        />
                                        <Text className="text-xs text-slate-400" text={item.modifiers || item.kind} />
                                    </View>
                                </View>
                                <Button
                                    className={`rounded-lg px-3 py-1.5 border ${canAfford ? "bg-amber-600 border-amber-300" : "bg-slate-800 border-slate-700 opacity-50"}`}
                                    disabled={!canAfford}
                                    onClick={() => bridge()?.BuyItem(idx)}
                                >
                                    <Text className={`text-xs font-bold ${canAfford ? "text-slate-950" : "text-slate-400"}`} text={`Buy ${item.value}g`} />
                                </Button>
                            </View>
                        )
                    })}
                </ScrollView>
            </View>

            {/* Party Bag (Sell) */}
            <View className="flex-1 bg-slate-900/85 border border-slate-700 rounded-xl p-3">
                <Text className="text-xs font-bold text-amber-300 mb-2" text={`PARTY INVENTORY — SELL (${state.inventory.length})`} />
                <ScrollView className="flex-1 max-h-80">
                    {state.inventory.length === 0 && (
                        <Text className="text-xs text-slate-500" text="Your bag is empty. Earn loot in battles!" />
                    )}
                    {state.inventory.map((item, idx) => {
                        const spr = icon(item.iconKey)
                        return (
                            <View
                                key={`inv-${idx}`}
                                className="flex-row items-center justify-between bg-slate-950/90 border border-slate-800 rounded-lg px-2.5 py-2 mb-1.5"
                            >
                                <View className="flex-row items-center flex-1 mr-2">
                                    <View className="w-9 h-9 rounded bg-slate-900 border border-slate-700 items-center justify-center mr-2.5">
                                        {spr && <Image sprite={spr} className="w-8 h-8" />}
                                    </View>
                                    <View className="flex-1">
                                        <Text
                                            className="text-xs font-bold text-slate-100"
                                            style={item.qualityColor ? { color: item.qualityColor } : undefined}
                                            text={item.name}
                                        />
                                        <Text className="text-xs text-slate-400" text={item.modifiers || item.kind} />
                                    </View>
                                </View>
                                <Button
                                    className="bg-slate-800 border border-amber-500/50 rounded-lg px-3 py-1.5"
                                    onClick={() => bridge()?.SellItem(idx)}
                                >
                                    <Text className="text-xs font-bold text-amber-200" text={`Sell +${item.sellValue}g`} />
                                </Button>
                            </View>
                        )
                    })}
                </ScrollView>
            </View>
        </View>
    )
}

export function InnPanel({ state }: { state: TownState }) {
    const hasWellRested = state.buffs.includes("well_rested")
    const hasIronSkin = state.buffs.includes("iron_skin")

    return (
        <View className="flex-row flex-1 items-start">
            <View className="flex-1 bg-slate-900/90 border border-amber-500/40 rounded-xl p-4 mr-3">
                <Text className="text-sm font-bold text-amber-300 mb-1" text="TAVERN HEARTH — FULL REST" />
                <Text className="text-xs text-slate-300 mb-4" text="Restore all heroes' Vitality, Physical Armor, and Magic Armor to 100% before heading out." />
                <Button
                    className={`rounded-xl px-4 py-2.5 border ${state.gold >= 25 ? "bg-emerald-600 border-emerald-300" : "bg-slate-800 border-slate-700 opacity-50"}`}
                    disabled={state.gold < 25}
                    onClick={() => bridge()?.HealAtInn()}
                >
                    <Text className="text-xs font-bold text-slate-950" text="Rest Party (25g)" />
                </Button>
            </View>

            <View className="flex-1 bg-slate-900/90 border border-amber-500/40 rounded-xl p-4 mr-3">
                <Text className="text-sm font-bold text-amber-300 mb-1" text="WELL RESTED BLESSING" />
                <Text className="text-xs text-slate-300 mb-4" text="Next expedition starts with +2 Bonus Action Points on Turn 1." />
                <Button
                    className={`rounded-xl px-4 py-2.5 border ${hasWellRested ? "bg-amber-950 border-amber-400" : state.gold >= 50 ? "bg-amber-600 border-amber-300" : "bg-slate-800 border-slate-700 opacity-50"}`}
                    disabled={hasWellRested || state.gold < 50}
                    onClick={() => bridge()?.BuyBuff("well_rested")}
                >
                    <Text className={`text-xs font-bold ${hasWellRested ? "text-amber-300" : "text-slate-950"}`} text={hasWellRested ? "ACTIVE" : "Buy Blessing (50g)"} />
                </Button>
            </View>

            <View className="flex-1 bg-slate-900/90 border border-amber-500/40 rounded-xl p-4">
                <Text className="text-sm font-bold text-amber-300 mb-1" text="IRON SKIN ELIXIR" />
                <Text className="text-xs text-slate-300 mb-4" text="Next expedition grants +15 Physical & Magic Armor to all heroes." />
                <Button
                    className={`rounded-xl px-4 py-2.5 border ${hasIronSkin ? "bg-amber-950 border-amber-400" : state.gold >= 40 ? "bg-sky-500 border-sky-200" : "bg-slate-800 border-slate-700 opacity-50"}`}
                    disabled={hasIronSkin || state.gold < 40}
                    onClick={() => bridge()?.BuyBuff("iron_skin")}
                >
                    <Text className={`text-xs font-bold ${hasIronSkin ? "text-amber-300" : "text-slate-950"}`} text={hasIronSkin ? "ACTIVE" : "Buy Elixir (40g)"} />
                </Button>
            </View>
        </View>
    )
}
