import { View, Text, Button, Image, ScrollView } from "onejs-react"
import { bridge, icon } from "../bridge"
import { ATTR_NAMES, SLOT_NAMES } from "../types"
import type { ItemInfo, MemberInfo } from "../types"

export function CampPanel({
    member,
    inventory,
}: {
    member: MemberInfo
    inventory: ItemInfo[]
}) {
    const scrollItems = inventory
        .map((item, idx) => ({ item, idx }))
        .filter((x) => x.item.kind.toLowerCase().includes("scroll"))
    const gearItems = inventory
        .map((item, idx) => ({ item, idx }))
        .filter((x) => x.item.kind.toLowerCase().includes("weapon") || x.item.kind.toLowerCase().includes("armor"))

    return (
        <View className="flex-row flex-1">
            {/* Left Column: Attributes & Equipment */}
            <View className="w-80 bg-slate-900/85 border border-slate-700 rounded-xl p-3 mr-3">
                <View className="flex-row items-center justify-between mb-2">
                    <Text className="text-xs font-bold text-amber-300" text="ATTRIBUTES" />
                    <Text
                        className={`text-xs font-bold ${member.attributePoints > 0 ? "text-emerald-300" : "text-slate-500"}`}
                        text={`Points: ${member.attributePoints}`}
                    />
                </View>

                <View className="flex-row flex-wrap mb-3">
                    {ATTR_NAMES.map((label, i) => (
                        <View
                            key={label}
                            className="w-24 bg-slate-950/90 border border-slate-700 rounded-lg px-2 py-1.5 flex-row items-center justify-between mr-1.5 mb-1.5"
                        >
                            <View>
                                <Text className="text-xs text-slate-400" text={label} />
                                <Text className="text-sm font-bold text-slate-100" text={`${member.attributes[i] ?? 10}`} />
                            </View>
                            {member.attributePoints > 0 && (
                                <Button
                                    className="bg-emerald-600 rounded px-1.5 py-0.5"
                                    onClick={() => bridge()?.SpendAttributePoint(member.memberIndex, i)}
                                >
                                    <Text className="text-xs font-bold text-slate-950" text="+" />
                                </Button>
                            )}
                        </View>
                    ))}
                </View>

                <Text className="text-xs font-bold text-amber-300 mb-1.5" text="EQUIPPED GEAR" />
                {SLOT_NAMES.map((slotName, slotIdx) => {
                    const equipped = member.equipment?.[slotIdx] ?? null
                    const spr = equipped ? icon(equipped.iconKey) : null
                    return (
                        <View
                            key={slotName}
                            className="flex-row items-center justify-between bg-slate-950/85 border border-slate-800 rounded-lg px-2.5 py-1.5 mb-1.5"
                        >
                            <View className="flex-row items-center flex-1 mr-2">
                                <View className="w-8 h-8 rounded bg-slate-900 border border-slate-700 items-center justify-center mr-2">
                                    {spr ? (
                                        <Image sprite={spr} className="w-7 h-7" />
                                    ) : (
                                        <Text className="text-xs text-slate-600" text="-" />
                                    )}
                                </View>
                                <View className="flex-1">
                                    <Text className="text-xs text-slate-400" text={slotName} />
                                    <Text
                                        className="text-xs font-bold text-slate-100"
                                        style={equipped?.qualityColor ? { color: equipped.qualityColor } : undefined}
                                        text={equipped ? equipped.name : "Empty"}
                                    />
                                </View>
                            </View>
                            {equipped && (
                                <Button
                                    className="bg-slate-800 border border-slate-600 rounded px-2 py-0.5"
                                    onClick={() => bridge()?.UnequipItem(member.memberIndex, slotIdx)}
                                >
                                    <Text className="text-xs text-slate-300" text="Unequip" />
                                </Button>
                            )}
                        </View>
                    )
                })}
            </View>

            {/* Right Column: Skill Loadout + Bag Gear / Scrolls */}
            <View className="flex-1 bg-slate-900/85 border border-slate-700 rounded-xl p-3">
                <Text
                    className="text-xs font-bold text-amber-300 mb-2"
                    text={`SKILL LOADOUT (${member.equippedSkills.length}/${member.maxEquippedSkills}) & LEARNED SKILLS`}
                />

                <ScrollView className="max-h-44 mb-3">
                    {member.learnedSkills.map((sk, idx) => {
                        const eqIdx = member.equippedSkills.findIndex((e) => e.id === sk.id)
                        const isEq = eqIdx >= 0
                        const spr = icon(sk.iconKey)
                        return (
                            <View
                                key={`${sk.id}-${idx}`}
                                className={`flex-row items-center justify-between rounded-lg px-2.5 py-1.5 mb-1.5 border ${isEq ? "bg-amber-950/50 border-amber-500/60" : "bg-slate-950/85 border-slate-800"}`}
                            >
                                <View className="flex-row items-center flex-1 mr-2">
                                    <View className="w-8 h-8 rounded bg-slate-900 border border-slate-700 items-center justify-center mr-2">
                                        {spr && <Image sprite={spr} className="w-7 h-7" />}
                                    </View>
                                    <View className="flex-1">
                                        <Text className="text-xs font-bold text-slate-100" text={`${sk.name} (${sk.apCost} AP, R${sk.range})`} />
                                        <Text className="text-xs text-slate-400" text={sk.description} />
                                    </View>
                                </View>
                                {isEq ? (
                                    <Button
                                        className="bg-slate-800 border border-amber-500/50 rounded px-2.5 py-1"
                                        onClick={() => bridge()?.UnequipSkill(member.memberIndex, eqIdx)}
                                    >
                                        <Text className="text-xs font-bold text-amber-200" text="Unequip" />
                                    </Button>
                                ) : (
                                    <Button
                                        className="bg-emerald-700 border border-emerald-400 rounded px-2.5 py-1"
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

                <Text className="text-xs font-bold text-amber-300 mb-1.5" text="PARTY BAG (EQUIP GEAR & READ SCROLLS)" />
                <ScrollView className="max-h-36">
                    {gearItems.length === 0 && scrollItems.length === 0 && (
                        <Text className="text-xs text-slate-500" text="No equippable gear or scrolls in bag. Visit Market!" />
                    )}
                    {gearItems.map(({ item, idx }) => (
                        <View
                            key={`gear-${idx}`}
                            className="flex-row items-center justify-between bg-slate-950/85 border border-slate-800 rounded-lg px-2.5 py-1.5 mb-1.5"
                        >
                            <View className="flex-1 mr-2">
                                <Text
                                    className="text-xs font-bold"
                                    style={item.qualityColor ? { color: item.qualityColor } : undefined}
                                    text={item.name}
                                />
                                <Text className="text-xs text-slate-400" text={item.modifiers || item.kind} />
                            </View>
                            <Button
                                className="bg-sky-700 border border-sky-400 rounded px-2.5 py-1"
                                onClick={() => bridge()?.EquipItem(member.memberIndex, idx)}
                            >
                                <Text className="text-xs font-bold text-white" text="Equip" />
                            </Button>
                        </View>
                    ))}
                    {scrollItems.map(({ item, idx }) => (
                        <View
                            key={`scroll-${idx}`}
                            className="flex-row items-center justify-between bg-slate-950/85 border border-purple-800/70 rounded-lg px-2.5 py-1.5 mb-1.5"
                        >
                            <View className="flex-1 mr-2">
                                <Text className="text-xs font-bold text-purple-300" text={item.name} />
                                <Text className="text-xs text-slate-400" text="Teaches skill to hero" />
                            </View>
                            <Button
                                className="bg-purple-700 border border-purple-400 rounded px-2.5 py-1"
                                onClick={() => bridge()?.UseScroll(member.memberIndex, idx)}
                            >
                                <Text className="text-xs font-bold text-white" text="Learn" />
                            </Button>
                        </View>
                    ))}
                </ScrollView>
            </View>
        </View>
    )
}
