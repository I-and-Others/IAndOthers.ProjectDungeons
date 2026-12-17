import { useState } from "react"
import { View, Text, Button, Image } from "onejs-react"
import { bridge, icon } from "../bridge"
import type { MemberInfo, SkillTreeNodeInfo } from "../types"

function TreeNodeCard({
    node,
    isSelected,
    onSelect,
    onUnlock,
}: {
    node: SkillTreeNodeInfo
    isSelected: boolean
    onSelect: () => void
    onUnlock: () => void
}) {
    const spr = icon(node.iconKey)
    const styleCls = node.unlocked
        ? "bg-amber-950/85 border-2 border-amber-400"
        : node.canUnlock
            ? "bg-emerald-950/80 border-2 border-emerald-400"
            : "bg-slate-900/90 border border-slate-700 opacity-65"

    return (
        <View
            className={`rounded-xl p-3 mb-2.5 ${styleCls} ${isSelected ? "border-amber-200" : ""}`}
            style={{ flexShrink: 0 }}
        >
            <View className="flex-row items-center justify-between mb-1.5" style={{ flexShrink: 0 }}>
                <Button
                    className="flex-row items-center flex-1 mr-3 bg-transparent border-0 p-0"
                    style={{ justifyContent: "flex-start", alignItems: "center", flexShrink: 1 }}
                    onClick={onSelect}
                >
                    <View
                        className="rounded-lg bg-slate-950 border border-slate-600 items-center justify-center mr-3 overflow-hidden"
                        style={{ width: 42, height: 42, flexShrink: 0 }}
                    >
                        {spr ? (
                            <Image sprite={spr} style={{ width: 38, height: 38 }} />
                        ) : (
                            <Text className="text-xs font-bold text-amber-300" text={node.title.slice(0, 2).toUpperCase()} />
                        )}
                    </View>
                    <View className="flex-1 items-start">
                        <Text className="text-sm font-bold text-slate-100 text-left" text={node.title} />
                        <Text
                            className={`text-xs text-left ${node.isPassive ? "text-sky-300" : "text-orange-300"}`}
                            text={node.isPassive ? `Tier ${node.tier} Passive` : `Tier ${node.tier} Active Skill`}
                        />
                    </View>
                </Button>

                {node.unlocked ? (
                    <View
                        className="bg-amber-500/20 border border-amber-400/80 rounded-lg items-center justify-center"
                        style={{ paddingLeft: 10, paddingRight: 10, paddingTop: 5, paddingBottom: 5, flexShrink: 0 }}
                    >
                        <Text className="text-xs font-bold text-amber-300" text="OWNED" />
                    </View>
                ) : node.canUnlock ? (
                    <Button
                        className="border border-emerald-300 rounded-lg items-center justify-center"
                        style={{ backgroundColor: "#10b981", paddingLeft: 12, paddingRight: 12, paddingTop: 6, paddingBottom: 6, flexShrink: 0 }}
                        onClick={onUnlock}
                    >
                        <Text className="text-xs font-bold text-slate-950" text="Unlock (1 SP)" />
                    </Button>
                ) : (
                    <View
                        className="bg-slate-950 border border-slate-700 rounded-lg items-center justify-center"
                        style={{ paddingLeft: 10, paddingRight: 10, paddingTop: 5, paddingBottom: 5, flexShrink: 0 }}
                    >
                        <Text className="text-xs font-bold text-slate-500" text="LOCKED" />
                    </View>
                )}
            </View>
            <Text
                className="text-xs text-slate-300"
                style={{ whiteSpace: "normal", marginTop: 2 }}
                text={node.description}
            />
        </View>
    )
}

export function SkillTreePanel({ member }: { member: MemberInfo }) {
    const [selectedNodeId, setSelectedNodeId] = useState<string>("")
    const nodes = member.skillTree || []
    const rootNode = nodes.find((n) => n.tier === 1) ?? null

    const branches = Array.from(new Set(nodes.filter((n) => n.tier > 1).map((n) => n.branch)))
    const selectedNode = nodes.find((n) => n.nodeId === selectedNodeId) ?? rootNode

    return (
        <View style={{ flexShrink: 0 }}>
            {/* Header Bar */}
            <View
                className="flex-row items-center justify-between bg-slate-900/90 border border-amber-500/35 rounded-xl px-4 py-2.5 mb-3"
                style={{ flexShrink: 0 }}
            >
                <View style={{ flexShrink: 1 }}>
                    <Text className="text-sm font-bold text-amber-300" text={`${member.name} — ${member.characterClass} Specialization`} />
                    <Text
                        className="text-xs text-slate-400"
                        style={{ marginTop: 2 }}
                        text={`Loadout Slots: ${member.equippedSkills.length}/${member.maxEquippedSkills}  |  Active Skills Learned: ${member.learnedSkills.length}`}
                    />
                </View>

                <View className="flex-row items-center" style={{ flexShrink: 0 }}>
                    <View
                        className={`border rounded-lg mr-2 items-center justify-center ${member.skillPoints > 0 ? "bg-emerald-950 border-emerald-400" : "bg-slate-950 border-slate-700"}`}
                        style={{ paddingLeft: 12, paddingRight: 12, paddingTop: 6, paddingBottom: 6, flexShrink: 0 }}
                    >
                        <Text
                            className={`text-xs font-bold ${member.skillPoints > 0 ? "text-emerald-300" : "text-slate-400"}`}
                            text={`Skill Points: ${member.skillPoints}`}
                        />
                    </View>

                    <Button
                        className="border border-slate-600 rounded-lg items-center justify-center"
                        style={{ backgroundColor: "#1e293b", paddingLeft: 12, paddingRight: 12, paddingTop: 6, paddingBottom: 6, flexShrink: 0 }}
                        onClick={() => bridge()?.ResetSkillTree(member.memberIndex)}
                    >
                        <Text className="text-xs font-bold text-slate-200" text="Reset Tree" />
                    </Button>
                </View>
            </View>

            {/* Tier 1 Core Root */}
            {rootNode && (
                <View className="mb-2" style={{ flexShrink: 0 }}>
                    <Text className="text-xs font-bold text-amber-300 mb-1.5" text="TIER 1 — CLASS CORE" />
                    <TreeNodeCard
                        node={rootNode}
                        isSelected={selectedNode?.nodeId === rootNode.nodeId}
                        onSelect={() => setSelectedNodeId(rootNode.nodeId)}
                        onUnlock={() => bridge()?.UnlockSkillNode(member.memberIndex, rootNode.nodeId)}
                    />
                </View>
            )}

            {/* Dual Specialization Branches */}
            <View className="flex-row" style={{ flexShrink: 0 }}>
                {branches.map((branchName, bIdx) => {
                    const branchNodes = nodes
                        .filter((n) => n.branch === branchName)
                        .sort((a, b) => a.tier - b.tier)
                    return (
                        <View
                            key={branchName}
                            className={`flex-1 bg-slate-900/65 border border-slate-700/80 rounded-xl p-3 ${bIdx === 0 ? "mr-3" : ""}`}
                            style={{ flexShrink: 0 }}
                        >
                            <Text className="text-xs font-bold text-amber-300 mb-2" text={`BRANCH: ${branchName.toUpperCase()}`} />
                            {branchNodes.map((n) => (
                                <TreeNodeCard
                                    key={n.nodeId}
                                    node={n}
                                    isSelected={selectedNode?.nodeId === n.nodeId}
                                    onSelect={() => setSelectedNodeId(n.nodeId)}
                                    onUnlock={() => bridge()?.UnlockSkillNode(member.memberIndex, n.nodeId)}
                                />
                            ))}
                        </View>
                    )
                })}
            </View>
        </View>
    )
}
