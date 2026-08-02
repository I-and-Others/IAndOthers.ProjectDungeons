import { useState, useEffect, useRef } from "react"
import { render, View, Label, Text, Button, Image, ScrollView, ScreenProvider } from "onejs-react"
import "onejs:tailwind"

// ============================================================================
// Hex Heroes — Town hub UI (OneJS / React 19 / Tailwind)
// Panels: Market (buy/sell), Inn (heal + journey buffs), Camp (gear/skills/
// attributes/scrolls), Journey (start expedition).
// ============================================================================

type ItemInfo = {
    name: string; quality: string; qualityColor: string; iconKey: string;
    value: number; sellValue: number; kind: string; modifiers: string;
}

type SkillInfo = { id: string; name: string; iconKey: string; apCost: number; range: number; description: string }

type MemberInfo = {
    memberIndex: number; name: string; characterClass: string; level: number;
    xp: number; xpToNext: number; attributePoints: number;
    attributes: number[]; portraitKey: string;
    equipment: (ItemInfo | null)[]; learnedSkills: SkillInfo[]; equippedSkills: SkillInfo[];
}

type TownState = {
    gold: number; buffs: string[]; lastResult: string; lastVictory: boolean;
    party: MemberInfo[]; inventory: ItemInfo[]; stock: ItemInfo[];
}

const bridge = () => {
    // In edit-mode preview the game assemblies aren't reachable from QuickJS —
    // swallow that so the HUD renders its "Press Play" state instead of erroring.
    try { return CS.ProjectDungeons.UI.TownBridge.Instance } catch { return null }
}
const ATTR_NAMES = ["STR", "FIN", "INT", "CON", "MEM", "WIT"]
const SLOT_NAMES = ["Main Hand", "Off Hand", "Head", "Chest", "Feet"]

const SPRITE_CACHE: Record<string, any> = {}
function icon(key: string): any {
    if (!key) return null
    if (SPRITE_CACHE[key]) return SPRITE_CACHE[key]
    const b = bridge()
    if (!b) return null
    const sprite = b.GetIcon(key)
    if (sprite) SPRITE_CACHE[key] = sprite
    return sprite || null
}

function useTownState(): TownState | null {
    const [state, setState] = useState<TownState | null>(null)
    const handlerRef = useRef<(json: string) => void>(() => {})
    useEffect(() => {
        const parse = (json: string) => { try { setState(JSON.parse(json)) } catch { /* keep last */ } }
        handlerRef.current = parse
        const refresh = () => { const b = bridge(); if (b) parse(b.GetTownStateJson()); else setState(null) }
        refresh()
        const poll = setInterval(refresh, 500)
        const b = bridge()
        if (b) b.add_OnStateChanged(handlerRef.current)
        return () => { clearInterval(poll); const bb = bridge(); if (bb) bb.remove_OnStateChanged(handlerRef.current) }
    }, [])
    return state
}

// ---------- shared atoms ----------

function ItemCard({ item, onClick, rightLabel, rightColor }: {
    item: ItemInfo; onClick?: () => void; rightLabel?: string; rightColor?: string
}) {
    const sprite = icon(item.iconKey)
    return (
        <View onClick={onClick}
            className="flex flex-row items-center rounded-md px-[8] py-[6] mb-[5]"
            style={{ backgroundColor: "rgba(20,26,42,0.85)", borderWidth: 1, borderColor: item.qualityColor }}>
            <View style={{ width: 30, height: 30, borderRadius: 6, overflow: "hidden", backgroundColor: "rgba(0,0,0,0.5)", alignItems: "center", justifyContent: "center", marginRight: 8 }}>
                {sprite ? <Image sprite={sprite} style={{ width: 28, height: 28 }} /> : <Text className="text-white text-[12px] font-bold">{item.name.charAt(0)}</Text>}
            </View>
            <View className="flex-1">
                <Text className="text-[11px] font-bold" style={{ color: item.qualityColor }}>{item.name}</Text>
                {item.modifiers ? <Text className="text-gray-400 text-[9px]">{item.modifiers}</Text> : <Text className="text-gray-500 text-[9px]">{item.kind}</Text>}
            </View>
            {rightLabel && (
                <Text className="text-[11px] font-bold ml-[6]" style={{ color: rightColor || "rgba(255,215,120,1)" }}>{rightLabel}</Text>
            )}
        </View>
    )
}

function TabButton({ label, active, onClick }: { label: string; active: boolean; onClick: () => void }) {
    return (
        <Button text={label} onClick={onClick}
            className="px-[18] py-[8] rounded-lg mx-[4]"
            style={{
                backgroundColor: active ? "rgba(200,150,40,0.9)" : "rgba(30,38,60,0.9)",
                color: active ? "black" : "white", fontSize: 13,
            }} />
    )
}

// ---------- panels ----------

function MarketPanel({ state }: { state: TownState }) {
    return (
        <View className="flex flex-row flex-1">
            <ScrollView className="flex-1 mr-[10]" mouseWheelScrollSize={6}>
                <Label className="text-amber-300 font-bold text-[13px] mb-[6]" text="Buy — Market Stock" />
                {state.stock.length === 0 && <Label className="text-gray-500 text-[11px]" text="Stock sold out — visit again later." />}
                {state.stock.map((item, i) => (
                    <ItemCard key={`s${i}`} item={item} rightLabel={`${item.value}g`}
                        onClick={() => bridge() && bridge().BuyItem(i)} />
                ))}
            </ScrollView>
            <ScrollView className="flex-1 ml-[10]" mouseWheelScrollSize={6}>
                <Label className="text-sky-300 font-bold text-[13px] mb-[6]" text="Sell — Inventory" />
                {state.inventory.length === 0 && <Label className="text-gray-500 text-[11px]" text="Nothing to sell yet — go on a journey!" />}
                {state.inventory.map((item, i) => (
                    <ItemCard key={`i${i}`} item={item} rightLabel={`${item.sellValue}g`} rightColor="rgba(120,220,160,1)"
                        onClick={() => bridge() && bridge().SellItem(i)} />
                ))}
            </ScrollView>
        </View>
    )
}

function InnPanel({ state }: { state: TownState }) {
    return (
        <View className="flex-1 px-[20]">
            <Label className="text-white font-bold text-[16px] mb-[4]" text="The Sleeping Dragon Inn" />
            <Label className="text-gray-400 text-[11px] mb-[14]" text="Rest up before your next journey." />
            <Button text={`Full Party Heal — 25g`} onClick={() => bridge() && bridge().HealAtInn()}
                className="px-[20] py-[10] rounded-lg mb-[18]"
                style={{ backgroundColor: "rgba(40,120,90,0.95)", color: "white", fontSize: 14 }} />
            <Label className="text-emerald-300 font-bold text-[13px] mb-[6]" text="Journey Buffs (consumed on your next expedition)" />
            <ItemCard item={{ name: "Well Rested", quality: "Rare", qualityColor: "#4d8cff", iconKey: "", value: 0, sellValue: 0, kind: "+2 AP for the next journey", modifiers: "" }}
                rightLabel="50g" onClick={() => bridge() && bridge().BuyBuff("well_rested")} />
            <ItemCard item={{ name: "Iron Skin", quality: "Rare", qualityColor: "#4d8cff", iconKey: "", value: 0, sellValue: 0, kind: "+15 armor for the next journey", modifiers: "" }}
                rightLabel="40g" onClick={() => bridge() && bridge().BuyBuff("iron_skin")} />
            {state.buffs.length > 0 && (
                <View className="mt-[10]">
                    <Label className="text-gray-300 text-[11px]" text={`Active: ${state.buffs.join(", ")}`} />
                </View>
            )}
        </View>
    )
}

function CampPanel({ state, selected, onSelect }: { state: TownState; selected: number; onSelect: (i: number) => void }) {
    const member = state.party[selected]
    if (!member) return null

    return (
        <View className="flex flex-row flex-1">
            {/* Member selector */}
            <View className="w-[140] mr-[10]">
                {state.party.map((m, i) => (
                    <View key={i} onClick={() => onSelect(i)}
                        className="rounded-md px-[8] py-[6] mb-[6]"
                        style={{ backgroundColor: i === selected ? "rgba(60,70,100,0.95)" : "rgba(20,26,42,0.85)", borderWidth: 1, borderColor: i === selected ? "rgba(255,215,80,0.8)" : "rgba(255,255,255,0.1)" }}>
                        <Label className="text-white font-bold text-[12px]" text={m.name} />
                        <Label className="text-gray-400 text-[9px]" text={`${m.characterClass} · Lv ${m.level}`} />
                        <Label className="text-gray-400 text-[9px]" text={`${m.xp}/${m.xpToNext} XP · ${m.attributePoints} pts`} />
                    </View>
                ))}
            </View>

            <ScrollView className="flex-1 mr-[10]" mouseWheelScrollSize={6}>
                <Label className="text-purple-300 font-bold text-[13px] mb-[6]" text="Attributes" />
                <View className="flex flex-row flex-wrap">
                    {member.attributes.map((value, i) => (
                        <View key={i} className="flex flex-row items-center rounded-md px-[8] py-[4] mr-[6] mb-[6]"
                            style={{ backgroundColor: "rgba(20,26,42,0.85)" }}>
                            <Text className="text-gray-300 text-[11px] font-bold w-[40]">{ATTR_NAMES[i]}</Text>
                            <Text className="text-white text-[12px] w-[24] text-center">{value}</Text>
                            {member.attributePoints > 0 && (
                                <Button text="+" className="ml-[4] rounded-sm" onClick={() => bridge() && bridge().SpendAttributePoint(selected, i)}
                                    style={{ backgroundColor: "rgba(120,160,90,0.9)", color: "white", fontSize: 12, minWidth: 22, minHeight: 20 }} />
                            )}
                        </View>
                    ))}
                </View>

                <Label className="text-amber-300 font-bold text-[13px] mb-[6] mt-[8]" text="Equipment (stats only — click a slot to unequip)" />
                <View className="flex flex-row flex-wrap">
                    {member.equipment.map((item, slot) => (
                        <View key={slot} onClick={() => item && bridge() && bridge().UnequipItem(selected, slot)}
                            className="rounded-md px-[8] py-[6] mr-[6] mb-[6]"
                            style={{ backgroundColor: "rgba(20,26,42,0.85)", borderWidth: 1, borderColor: item ? item.qualityColor : "rgba(255,255,255,0.1)", minWidth: 110 }}>
                            <Text className="text-gray-500 text-[8px]">{SLOT_NAMES[slot]}</Text>
                            {item ? <Text className="text-[11px] font-bold" style={{ color: item.qualityColor }}>{item.name}</Text> : <Text className="text-gray-500 text-[10px]">Empty</Text>}
                        </View>
                    ))}
                </View>

                <Label className="text-emerald-300 font-bold text-[13px] mb-[6] mt-[8]" text="Equipped Skills (click to unequip)" />
                <View className="flex flex-row flex-wrap">
                    {member.equippedSkills.map((skill, i) => (
                        <View key={skill.id} onClick={() => bridge() && bridge().UnequipSkill(selected, i)}
                            className="rounded-md px-[8] py-[6] mr-[6] mb-[6]"
                            style={{ backgroundColor: "rgba(20,26,42,0.85)", borderWidth: 1, borderColor: "rgba(120,220,160,0.5)" }}>
                            <Label className="text-white text-[11px] font-bold" text={skill.name} />
                            <Label className="text-gray-400 text-[9px]" text={`${skill.apCost} AP · ${skill.range} range`} />
                        </View>
                    ))}
                </View>

                <Label className="text-sky-300 font-bold text-[13px] mb-[6] mt-[8]" text="Learned Skills (click to equip)" />
                <View className="flex flex-row flex-wrap">
                    {member.learnedSkills.map((skill, i) => {
                        const equipped = member.equippedSkills.some((s) => s.id === skill.id)
                        return (
                            <View key={skill.id}
                                onClick={() => !equipped && bridge() && bridge().EquipSkill(selected, i)}
                                className="rounded-md px-[8] py-[6] mr-[6] mb-[6]"
                                style={{ backgroundColor: "rgba(20,26,42,0.85)", borderWidth: 1, borderColor: equipped ? "rgba(120,220,160,0.9)" : "rgba(120,170,255,0.4)", opacity: equipped ? 0.55 : 1 }}>
                                <Label className="text-white text-[11px] font-bold" text={`${skill.name}${equipped ? " ✓" : ""}`} />
                                <Label className="text-gray-400 text-[9px]" text={`${skill.apCost} AP · ${skill.range} range`} />
                            </View>
                        )
                    })}
                </View>
            </ScrollView>

            {/* Inventory + scrolls */}
            <ScrollView className="w-[280] ml-[10]" mouseWheelScrollSize={6}>
                <Label className="text-amber-300 font-bold text-[13px] mb-[6]" text="Inventory (click to equip)" />
                {state.inventory.map((item, i) => (
                    <ItemCard key={`c${i}`} item={item}
                        onClick={() => {
                            if (!bridge()) return
                            if (item.kind === "scroll") bridge().UseScroll(selected, i)
                            else bridge().EquipItem(selected, i)
                        }} />
                ))}
                {state.inventory.length === 0 && <Label className="text-gray-500 text-[10px]" text="Empty inventory." />}
                <Label className="text-gray-500 text-[9px] mt-[8]" text="Scrolls teach new skills; gear equips to its slot." />
            </ScrollView>
        </View>
    )
}

function JourneyPanel({ state }: { state: TownState }) {
    return (
        <View className="flex-1 items-center justify-center">
            <Label className="text-white font-bold text-[18px] mb-[6]" text="Journey Gate" />
            <Label className="text-gray-400 text-[12px] mb-[4]" text="Venture into the wilds: fight scaled enemies, earn XP," />
            <Label className="text-gray-400 text-[12px] mb-[18]" text="gold and loot — and maybe a skill scroll or two." />
            <View className="mb-[18]">
                {state.party.map((m) => (
                    <Label key={m.memberIndex} className="text-gray-300 text-[12px] text-center mb-[2]"
                        text={`${m.name} — Lv ${m.level} (${m.xp}/${m.xpToNext} XP)`} />
                ))}
            </View>
            {state.buffs.length > 0 && (
                <Label className="text-emerald-300 text-[11px] mb-[14]" text={`Buffs ready: ${state.buffs.join(", ")}`} />
            )}
            <Button text="⚔ Start Expedition" onClick={() => bridge() && bridge().StartJourney()}
                className="px-[32] py-[14] rounded-lg"
                style={{ backgroundColor: "rgba(170,50,40,0.95)", color: "white", fontSize: 17 }} />
        </View>
    )
}

// ---------- app ----------

function App() {
    const state = useTownState()
    const [tab, setTab] = useState<"market" | "inn" | "camp" | "journey">("market")
    const [member, setMember] = useState(0)

    if (!state) {
        return (
            <View className="flex-1 items-center justify-center" style={{ backgroundColor: "rgba(10,14,24,0.9)" }}>
                <Label className="text-gray-300 text-[16px]" text="Press Play to enter the town..." />
            </View>
        )
    }

    return (
        <View className="flex-1" pickingMode="Ignore" style={{ backgroundColor: "rgba(12,16,26,0.88)" }}>

            {/* Header */}
            <View className="flex flex-row items-center justify-between px-[20] py-[10]" pickingMode="Ignore"
                style={{ borderBottomWidth: 1, borderBottomColor: "rgba(255,255,255,0.08)" }}>
                <View>
                    <Label className="text-amber-300 font-bold text-[20px]" text="WELCOME TO THE TOWN" />
                    {state.lastResult && (
                        <Label className="text-[11px]" style={{ color: state.lastVictory ? "rgba(120,220,160,1)" : "rgba(230,110,110,1)" }}
                            text={`Last journey: ${state.lastResult}`} />
                    )}
                </View>
                <View className="flex flex-row items-center rounded-full px-[14] py-[6]" style={{ backgroundColor: "rgba(10,15,28,0.8)" }}>
                    <Text className="text-amber-300 font-bold text-[15px]">{state.gold}</Text>
                    <Text className="text-amber-500 text-[13px] ml-[4]">⛃</Text>
                </View>
            </View>

            {/* Tabs */}
            <View className="flex flex-row items-center justify-center py-[10]">
                <TabButton label="🏪 Market" active={tab === "market"} onClick={() => setTab("market")} />
                <TabButton label="🏨 Inn" active={tab === "inn"} onClick={() => setTab("inn")} />
                <TabButton label="⛺ Camp" active={tab === "camp"} onClick={() => setTab("camp")} />
                <TabButton label="🚪 Journey" active={tab === "journey"} onClick={() => setTab("journey")} />
            </View>

            {/* Panel */}
            <View className="flex-1 px-[20] pb-[20]">
                {tab === "market" && <MarketPanel state={state} />}
                {tab === "inn" && <InnPanel state={state} />}
                {tab === "camp" && <CampPanel state={state} selected={member} onSelect={setMember} />}
                {tab === "journey" && <JourneyPanel state={state} />}
            </View>
        </View>
    )
}

render(
    <ScreenProvider>
        <App />
    </ScreenProvider>,
    __root
)

export function onPlay() { }
export function onStop() { }
