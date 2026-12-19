package com.movtery.zalithlauncher.game.addons.modloader.fusion

import com.movtery.zalithlauncher.game.addons.modloader.ModLoader
import com.movtery.zalithlauncher.game.addons.modloader.modlike.ModVersion
import com.movtery.zalithlauncher.game.addons.modloader.modlike.ModVersions
import com.movtery.zalithlauncher.game.download.addon.platform.PlatformDependencyType
import com.movtery.zalithlauncher.game.download.addon.platform.mcim.mapMCIMMirrorUrls
import com.movtery.zalithlauncher.game.download.addon.platform.mirroredModrinthSource
import com.movtery.zalithlauncher.game.download.addon.platform.mirroredPlatformSearcher
import com.movtery.zalithlauncher.game.download.addon.platform.modrinth.models.getPrimary
import com.movtery.zalithlauncher.game.version.installed.Version
import com.movtery.zalithlauncher.utils.logging.Logger
import com.movtery.zalithlauncher.utils.network.downloadFileFromSources
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import org.json.JSONObject
import java.io.File
import java.io.FileInputStream
import java.security.MessageDigest
import java.util.concurrent.ConcurrentHashMap
import java.util.zip.ZipFile

private const val TAG = "FusionLoader"

const val FUSION_MARKER_FILE = "pcl_fusion.json"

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
    KILT,
    SMART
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

data class FusionConvertReport(
    val totalScanned: Int = 0,
    val alreadyCompatible: Int = 0,
    val converted: Int = 0,
    val dependenciesAdded: Int = 0,
    val notFound: Int = 0,
    val skipped: Int = 0
)

private class GenericModrinthVersions(projectId: String) : ModVersions(projectId)

object FusionLoaderManager {
    private val versionClients = ConcurrentHashMap<String, GenericModrinthVersions>()

    private fun clientFor(projectId: String): GenericModrinthVersions =
        versionClients.getOrPut(projectId) { GenericModrinthVersions(projectId) }

    /**
     * 判断是否为高版本（1.20.1 及以上，含 1.21.x 和 26.x+）。低版本返回 false。
     */
    fun isModernMcVersion(mcVersion: String): Boolean {
        val parts = mcVersion.trim().split('.')
        val major = parts.getOrNull(0)?.toIntOrNull() ?: return false
        if (major >= 26 || major > 1) return true
        if (major == 1 && parts.size >= 2) {
            val minor = parts[1].toIntOrNull() ?: return false
            if (minor >= 21) return true
            if (minor == 20 && parts.size >= 3) {
                val patch = parts[2].substringBefore('-').toIntOrNull() ?: return false
                return patch >= 1
            }
        }
        return false
    }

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

    private fun pickBest(list: List<ModVersion>?, loaderSlug: String?, requireExact: Boolean = false): ModVersion? {
        if (list.isNullOrEmpty()) return null
        if (loaderSlug.isNullOrEmpty()) return list.first()
        val exact = list.firstOrNull { mv ->
            mv.version.loaders.any { it.equals(loaderSlug, ignoreCase = true) }
        }
        return if (requireExact) exact else (exact ?: list.first())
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
                    note = "MC $mcVersion 暂未发布 Sinytra Connector（目前原生支持 1.20.1 / 1.21 / 1.21.1 / 26.1.2 / 26.2 等）；可直接使用「全版本智能融合」。"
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
                "1.20.1 融合模式：Forge 底座 + Sinytra Connector，可同时加载 Forge、Fabric 与早期兼容 Forge 的 NeoForge 模组，并启用启动前自动换端。"
            } else {
                "1.21+/26.x 融合模式：NeoForge 底座 + Sinytra Connector，可同时加载 NeoForge 与 Fabric 模组，并启用启动前自动换端。"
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
                    note = "MC $mcVersion 暂未发布 Kilt（目前原生支持 1.20.1 / 1.21.1）；可直接使用「全版本智能融合」。"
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

    /**
     * 全高版本智能融合（1.20.1 ~ 26.4.1+ 全部覆盖，跳过低版本）。
     * 有 Connector 时走 L1 原生融合 + 自动换端；仅有 FFAPI / Launchpad（如 26.1 / 26.1.1）时自动带上；
     * 其余高版本均启用 L3 启动前异端模组自动换端。
     */
    suspend fun fetchSmartBundle(
        mcVersion: String,
        connectorBundle: FusionBundle?,
        hasNeoForge: Boolean,
        hasForge: Boolean,
        hasFabric: Boolean
    ): FusionBundle {
        if (!isModernMcVersion(mcVersion)) {
            return FusionBundle(
                mode = FusionMode.SMART,
                supported = false,
                note = "MC $mcVersion 属于低版本（< 1.20.1），按设置不启用全高版本智能融合。"
            )
        }

        if (connectorBundle?.supported == true) {
            return FusionBundle(
                mode = FusionMode.SMART,
                supported = true,
                baseLoader = connectorBundle.baseLoader,
                mods = connectorBundle.mods,
                note = "全高版本智能融合（L1 原生融合）：${connectorBundle.baseLoader?.displayName} + Sinytra Connector + 启动前异端模组自动换端。"
            )
        }

        val baseLoader = when {
            hasNeoForge -> ModLoader.NEOFORGE
            hasForge -> ModLoader.FORGE
            hasFabric -> ModLoader.FABRIC
            else -> if (mcVersion.startsWith("26.") || mcVersion.startsWith("1.21")) ModLoader.NEOFORGE else ModLoader.FORGE
        }
        val loaderSlug = baseLoader.displayName.lowercase()
        val mods = mutableListOf<FusionModEntry>()
        val seen = mutableSetOf<String>()

        if (loaderSlug == "neoforge" || loaderSlug == "forge") {
            try {
                val ffapi = pickBest(
                    clientFor(FORGIFIED_FABRIC_API_PROJECT_ID).fetchVersionList(mcVersion),
                    loaderSlug,
                    requireExact = true
                )
                if (ffapi != null && seen.add(FORGIFIED_FABRIC_API_PROJECT_ID)) {
                    mods.add(FusionModEntry(FORGIFIED_FABRIC_API_PROJECT_ID, "Forgified Fabric API", ffapi, optional = true))
                }
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                Logger.warning(TAG, "Optional Forgified Fabric API probe failed for $mcVersion", e)
            }
            try {
                val lp = pickBest(
                    clientFor(LAUNCHPAD_PROJECT_ID).fetchVersionList(mcVersion),
                    loaderSlug,
                    requireExact = true
                )
                if (lp != null && seen.add(LAUNCHPAD_PROJECT_ID)) {
                    mods.add(FusionModEntry(LAUNCHPAD_PROJECT_ID, "Launchpad", lp, optional = true))
                }
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                Logger.warning(TAG, "Optional Launchpad probe failed for $mcVersion", e)
            }
        }

        val note = if (mods.isNotEmpty()) {
            "全高版本智能融合（L2 基础桥接 + 自动换端）：${baseLoader.displayName} 底座 + 桥接组件，启动前自动把异端模组替换为 ${baseLoader.displayName} 原生版（备份到 mods/.fusion_backup/）。"
        } else {
            "全高版本智能融合（L3 自动换端）：MC $mcVersion 暂无官方字节码兼容层，将使用 ${baseLoader.displayName} 底座并在启动前自动扫描 mods/，通过 Modrinth SHA-1 把异端模组替换为 ${baseLoader.displayName} 原生版（备份到 mods/.fusion_backup/，不崩溃、不丢文件）。"
        }

        return FusionBundle(
            mode = FusionMode.SMART,
            supported = true,
            baseLoader = baseLoader,
            mods = mods,
            note = note
        )
    }

    fun buildMarkerJson(mode: FusionMode, mcVersion: String, baseLoader: ModLoader?): String? {
        if (mode == FusionMode.NONE) return null
        return JSONObject().apply {
            put("mode", mode.name.lowercase())
            put("mcVersion", mcVersion)
            put("baseLoader", baseLoader?.displayName ?: "")
            put("autoConvert", true)
            put("updatedAt", System.currentTimeMillis())
        }.toString(2)
    }

    fun writeMarker(versionDir: File, json: String) {
        runCatching {
            File(versionDir, FUSION_MARKER_FILE).writeText(json)
            Logger.info(TAG, "Wrote $FUSION_MARKER_FILE to ${versionDir.absolutePath}")
        }.onFailure {
            Logger.warning(TAG, "Failed to write $FUSION_MARKER_FILE", it)
        }
    }

    fun readMarker(versionDir: File): JSONObject? {
        val f = File(versionDir, FUSION_MARKER_FILE)
        if (!f.exists()) return null
        return runCatching { JSONObject(f.readText()) }.getOrNull()
    }

    private fun detectJarLoaders(jarFile: File): Set<String> {
        val found = mutableSetOf<String>()
        runCatching {
            ZipFile(jarFile).use { zip ->
                if (zip.getEntry("META-INF/neoforge.mods.toml") != null) found.add("neoforge")
                if (zip.getEntry("META-INF/mods.toml") != null) found.add("forge")
                if (zip.getEntry("fabric.mod.json") != null) found.add("fabric")
                if (zip.getEntry("quilt.mod.json") != null) found.add("quilt")
            }
        }
        return found
    }

    private fun isBridgeJar(name: String): Boolean {
        val low = name.lowercase()
        return low.startsWith("connector-") ||
            low.startsWith("connectorextras-") ||
            low.startsWith("forgified-fabric-api") ||
            low.startsWith("launchpad-") ||
            low.startsWith("kilt-") ||
            low.startsWith("optifine") ||
            low.startsWith("optifabric")
    }

    private fun computeSha1(file: File): String {
        val md = MessageDigest.getInstance("SHA-1")
        FileInputStream(file).use { fis ->
            val buf = ByteArray(8192)
            while (true) {
                val read = fis.read(buf)
                if (read <= 0) break
                md.update(buf, 0, read)
            }
        }
        return md.digest().joinToString("") { "%02x".format(it) }
    }

    /**
     * 启动前自动扫描 mods/，若实例启用了 pcl_fusion.json 且 autoConvert=true，
     * 则把与底座不匹配的异端模组通过 Modrinth SHA-1 批量反查并自动替换为原生版（备份原文件）。
     */
    suspend fun autoConvertInstanceMods(version: Version, force: Boolean = false): FusionConvertReport =
        withContext(Dispatchers.IO) {
            val marker = readMarker(version.getVersionPath())
            if (!force && (marker == null || !marker.optBoolean("autoConvert", false))) {
                return@withContext FusionConvertReport()
            }
            val info = version.getVersionInfo() ?: return@withContext FusionConvertReport()
            val mcVer = info.minecraftVersion
            if (!isModernMcVersion(mcVer)) return@withContext FusionConvertReport()

            val baseSlug = when {
                info.loaderInfos.any { it.loader == ModLoader.NEOFORGE } -> "neoforge"
                info.loaderInfos.any { it.loader == ModLoader.FORGE } -> "forge"
                info.loaderInfos.any { it.loader == ModLoader.FABRIC } -> "fabric"
                else -> return@withContext FusionConvertReport()
            }
            val allowFabricBridge = marker?.optString("mode").equals("connector", ignoreCase = true)

            val modsDir = File(version.getGameDir(), "mods")
            if (!modsDir.exists() || !modsDir.isDirectory) return@withContext FusionConvertReport()

            val jars = modsDir.listFiles { f -> f.isFile && f.name.endsWith(".jar", ignoreCase = true) }
                ?: return@withContext FusionConvertReport()

            var scanned = 0
            var alreadyCompat = 0
            var skipped = 0
            var converted = 0
            var depsAdded = 0
            var notFound = 0

            val existingNames = jars.map { it.name.lowercase() }.toMutableSet()
            val candidates = mutableListOf<Pair<File, String>>()

            for (jar in jars) {
                scanned++
                if (isBridgeJar(jar.name)) {
                    alreadyCompat++
                    continue
                }
                val loaders = detectJarLoaders(jar)
                if (loaders.isEmpty()) {
                    skipped++
                    continue
                }
                if (loaders.contains(baseSlug)) {
                    alreadyCompat++
                    continue
                }
                if (allowFabricBridge && (loaders.contains("fabric") || loaders.contains("quilt"))) {
                    alreadyCompat++
                    continue
                }
                val sha1 = runCatching { computeSha1(jar) }.getOrNull()
                if (sha1.isNullOrEmpty()) {
                    skipped++
                    continue
                }
                candidates.add(jar to sha1)
            }

            if (candidates.isEmpty()) {
                return@withContext FusionConvertReport(
                    totalScanned = scanned,
                    alreadyCompatible = alreadyCompat,
                    skipped = skipped
                )
            }

            val hashMap = runCatching {
                mirroredPlatformSearcher(mirroredModrinthSource()) { searcher ->
                    searcher.getVersionFiles(sha1List = candidates.map { it.second }.distinct())
                }
            }.getOrElse { e ->
                Logger.warning(TAG, "Batch Modrinth SHA-1 lookup failed", e)
                return@withContext FusionConvertReport(
                    totalScanned = scanned,
                    alreadyCompatible = alreadyCompat,
                    skipped = skipped + candidates.size
                )
            }

            val backupDir = File(modsDir, ".fusion_backup")
            val seenDepIds = mutableSetOf<String>()

            for ((jarFile, sha1) in candidates) {
                val hit = hashMap[sha1]
                if (hit == null) {
                    notFound++
                    continue
                }
                val projId = hit.projectId
                try {
                    val nativeVer = pickBest(
                        clientFor(projId).fetchVersionList(mcVer),
                        baseSlug,
                        requireExact = true
                    )
                    if (nativeVer == null) {
                        notFound++
                        continue
                    }
                    val file = nativeVer.version.files.getPrimary() ?: nativeVer.file
                    if (!backupDir.exists()) backupDir.mkdirs()
                    val backupFile = File(backupDir, jarFile.name)
                    if (backupFile.exists()) backupFile.delete()
                    if (!jarFile.renameTo(backupFile)) {
                        jarFile.copyTo(backupFile, overwrite = true)
                        jarFile.delete()
                    }
                    val targetFile = File(modsDir, file.fileName)
                    downloadFileFromSources(
                        urls = file.url.mapMCIMMirrorUrls(),
                        sha1 = file.hashes.sha1,
                        outputFile = targetFile
                    )
                    existingNames.add(file.fileName.lowercase())
                    converted++
                    Logger.info(TAG, "Fusion auto-converted: ${jarFile.name} -> ${file.fileName}")

                    // 补齐必选依赖
                    val deps = mutableListOf<FusionModEntry>()
                    appendRequiredDependencies(nativeVer, mcVer, baseSlug, deps, seenDepIds)
                    for (dep in deps) {
                        val depFile = dep.modVersion.file
                        if (existingNames.contains(depFile.fileName.lowercase())) continue
                        runCatching {
                            downloadFileFromSources(
                                urls = depFile.url.mapMCIMMirrorUrls(),
                                sha1 = depFile.hashes.sha1,
                                outputFile = File(modsDir, depFile.fileName)
                            )
                            existingNames.add(depFile.fileName.lowercase())
                            depsAdded++
                            Logger.info(TAG, "Fusion auto-added dependency: ${depFile.fileName}")
                        }.onFailure {
                            Logger.warning(TAG, "Failed to download fusion dep ${depFile.fileName}", it)
                        }
                    }
                } catch (e: CancellationException) {
                    throw e
                } catch (e: Exception) {
                    skipped++
                    Logger.warning(TAG, "Failed to convert ${jarFile.name}", e)
                }
            }

            FusionConvertReport(
                totalScanned = scanned,
                alreadyCompatible = alreadyCompat,
                converted = converted,
                dependenciesAdded = depsAdded,
                notFound = notFound,
                skipped = skipped
            )
        }
}
