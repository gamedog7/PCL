package com.movtery.zalithlauncher.game.addons.modloader.fusion

import com.movtery.zalithlauncher.game.addons.modloader.ModLoader
import com.movtery.zalithlauncher.game.addons.modloader.modlike.ModVersion
import com.movtery.zalithlauncher.game.addons.modloader.modlike.ModVersions
import com.movtery.zalithlauncher.game.download.addon.platform.PlatformDependencyType
import com.movtery.zalithlauncher.utils.logging.Logger
import kotlinx.coroutines.CancellationException
import java.util.concurrent.ConcurrentHashMap

private const val TAG = "FusionLoader"

const val CONNECTOR_PROJECT_ID = "u58R1TMW"
const val FORGIFIED_FABRIC_API_PROJECT_ID = "Aqlf1Shp"
const val CONNECTOR_EXTRAS_PROJECT_ID = "FYpiwiBR"
const val KILT_PROJECT_ID = "t87XZEqv"
const val FABRIC_API_PROJECT_ID = "P7dR8mSH"
const val FABRIC_KOTLIN_PROJECT_ID = "Ha28R6CL"
const val LAUNCHPAD_PROJECT_ID = "voWgQoWV"

enum class FusionMode {
    NONE,
    CONNECTOR,
    KILT
}

data class FusionModEntry(
    val projectId: String,
    val displayName: String,
    val modVersion: ModVersion,
    val optional: Boolean = false
)

data class FusionBundle(
    val mode: FusionMode,
    val supported: Boolean,
    val baseLoader: ModLoader? = null,
    val mods: List<FusionModEntry> = emptyList(),
    val note: String? = null,
    val error: String? = null
)

private class GenericModrinthVersions(projectId: String) : ModVersions(projectId)

object FusionLoaderManager {
    private val versionClients = ConcurrentHashMap<String, GenericModrinthVersions>()

    private fun clientFor(projectId: String): GenericModrinthVersions =
        versionClients.getOrPut(projectId) { GenericModrinthVersions(projectId) }

    private fun friendlyName(projectId: String): String = when (projectId) {
        CONNECTOR_PROJECT_ID -> "Sinytra Connector"
        FORGIFIED_FABRIC_API_PROJECT_ID -> "Forgified Fabric API"
        CONNECTOR_EXTRAS_PROJECT_ID -> "Connector Extras"
        KILT_PROJECT_ID -> "Kilt"
        FABRIC_API_PROJECT_ID -> "Fabric API"
        FABRIC_KOTLIN_PROJECT_ID -> "Fabric Language Kotlin"
        LAUNCHPAD_PROJECT_ID -> "Launchpad"
        else -> projectId
    }

    private fun pickBest(list: List<ModVersion>?, loaderSlug: String?): ModVersion? {
        if (list.isNullOrEmpty()) return null
        if (loaderSlug.isNullOrEmpty()) return list.first()
        return list.firstOrNull { mv ->
            mv.version.loaders.any { it.equals(loaderSlug, ignoreCase = true) }
        } ?: list.first()
    }

    private suspend fun appendRequiredDependencies(
        root: ModVersion,
        mcVersion: String,
        loaderSlug: String,
        target: MutableList<FusionModEntry>,
        seenIds: MutableSet<String>
    ) {
        for (dep in root.version.dependencies) {
            if (dep.dependencyType != PlatformDependencyType.REQUIRED) continue
            val pid = dep.projectId ?: continue
            if (!seenIds.add(pid)) continue
            try {
                val depList = clientFor(pid).fetchVersionList(mcVersion)
                val picked = pickBest(depList, loaderSlug) ?: continue
                target.add(FusionModEntry(pid, friendlyName(pid), picked))
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                Logger.warning(TAG, "Failed to resolve fusion dependency $pid for $mcVersion", e)
            }
        }
    }

    suspend fun fetchConnectorBundle(mcVersion: String): FusionBundle {
        return try {
            val connectorList = clientFor(CONNECTOR_PROJECT_ID).fetchVersionList(mcVersion)
            val main = pickBest(connectorList, null)
                ?: return FusionBundle(
                    mode = FusionMode.CONNECTOR,
                    supported = false,
                    note = "MC $mcVersion 暂未发布 Sinytra Connector（目前支持 1.20.1 / 1.21 / 1.21.1 / 26.1.2 / 26.2 等）"
                )
            val hasNeo = main.version.loaders.any { it.equals("neoforge", ignoreCase = true) }
            val hasForge = main.version.loaders.any { it.equals("forge", ignoreCase = true) }
            val loaderSlug = if (hasNeo && !hasForge) "neoforge" else if (hasForge) "forge" else "neoforge"
            val baseLoader = if (loaderSlug == "forge") ModLoader.FORGE else ModLoader.NEOFORGE

            val mods = mutableListOf<FusionModEntry>()
            val seen = mutableSetOf<String>()
            mods.add(FusionModEntry(CONNECTOR_PROJECT_ID, "Sinytra Connector", main))
            seen.add(CONNECTOR_PROJECT_ID)

            appendRequiredDependencies(main, mcVersion, loaderSlug, mods, seen)

            if (seen.add(FORGIFIED_FABRIC_API_PROJECT_ID)) {
                try {
                    val ffapi = pickBest(clientFor(FORGIFIED_FABRIC_API_PROJECT_ID).fetchVersionList(mcVersion), loaderSlug)
                    if (ffapi != null) {
                        mods.add(FusionModEntry(FORGIFIED_FABRIC_API_PROJECT_ID, "Forgified Fabric API", ffapi))
                    }
                } catch (e: CancellationException) {
                    throw e
                } catch (e: Exception) {
                    Logger.warning(TAG, "Failed to fetch fallback Forgified Fabric API for $mcVersion", e)
                }
            }

            if (seen.add(CONNECTOR_EXTRAS_PROJECT_ID)) {
                try {
                    val extras = pickBest(clientFor(CONNECTOR_EXTRAS_PROJECT_ID).fetchVersionList(mcVersion), loaderSlug)
                    if (extras != null) {
                        mods.add(FusionModEntry(CONNECTOR_EXTRAS_PROJECT_ID, "Connector Extras", extras, optional = true))
                    }
                } catch (e: CancellationException) {
                    throw e
                } catch (e: Exception) {
                    Logger.warning(TAG, "Failed to fetch optional Connector Extras for $mcVersion", e)
                }
            }

            val note = if (baseLoader == ModLoader.FORGE) {
                "1.20.1 融合模式：Forge 底座 + Sinytra Connector，可同时加载 Forge、Fabric 与早期兼容 Forge 的 NeoForge 模组。"
            } else {
                "1.21+ 融合模式：NeoForge 底座 + Sinytra Connector，可同时加载 NeoForge 与 Fabric 模组（1.20.2+ 的 NeoForge 与新版 Forge API 已分家，暂无稳定 Forge→NeoForge 桥接层；如需老 Forge 独享模组请选择 1.20.1 融合版）。"
            }

            FusionBundle(
                mode = FusionMode.CONNECTOR,
                supported = true,
                baseLoader = baseLoader,
                mods = mods,
                note = note
            )
        } catch (e: CancellationException) {
            throw e
        } catch (e: Exception) {
            Logger.warning(TAG, "Failed to fetch Sinytra Connector bundle for $mcVersion", e)
            FusionBundle(
                mode = FusionMode.CONNECTOR,
                supported = false,
                error = e.message ?: "Unknown error"
            )
        }
    }

    suspend fun fetchKiltBundle(mcVersion: String): FusionBundle {
        return try {
            val kiltList = clientFor(KILT_PROJECT_ID).fetchVersionList(mcVersion)
            val main = pickBest(kiltList, "fabric")
                ?: return FusionBundle(
                    mode = FusionMode.KILT,
                    supported = false,
                    note = "MC $mcVersion 暂未发布 Kilt（目前支持 1.20.1 / 1.21.1）"
                )
            val mods = mutableListOf<FusionModEntry>()
            val seen = mutableSetOf<String>()
            mods.add(FusionModEntry(KILT_PROJECT_ID, "Kilt", main))
            seen.add(KILT_PROJECT_ID)

            appendRequiredDependencies(main, mcVersion, "fabric", mods, seen)

            FusionBundle(
                mode = FusionMode.KILT,
                supported = true,
                baseLoader = ModLoader.FABRIC,
                mods = mods,
                note = "Kilt 反向融合：Fabric 底座加载部分 Forge / NeoForge 模组（自动包含 Fabric API 与 Fabric Language Kotlin；实验性方案）。"
            )
        } catch (e: CancellationException) {
            throw e
        } catch (e: Exception) {
            Logger.warning(TAG, "Failed to fetch Kilt bundle for $mcVersion", e)
            FusionBundle(
                mode = FusionMode.KILT,
                supported = false,
                error = e.message ?: "Unknown error"
            )
        }
    }
}
