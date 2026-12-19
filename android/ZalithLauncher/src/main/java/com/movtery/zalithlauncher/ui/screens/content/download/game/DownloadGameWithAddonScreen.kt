/*
 * Zalith Launcher 2
 * Copyright (C) 2025-2026 MovTery <movtery228@qq.com> and contributors
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.
 * See the GNU General Public License for more details.
 *
 * You should have received a copy of the GNU General Public License
 * along with this program.  If not, see <https://www.gnu.org/licenses/gpl-3.0.txt>.
 */

package com.movtery.zalithlauncher.ui.screens.content.download.game

import androidx.compose.animation.AnimatedVisibility
import androidx.compose.animation.animateContentSize
import androidx.compose.foundation.Image
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Button
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import androidx.lifecycle.viewmodel.compose.viewModel
import com.movtery.zalithlauncher.R
import com.movtery.zalithlauncher.game.addons.modloader.ModLoader
import com.movtery.zalithlauncher.game.addons.modloader.fabriclike.fabric.FabricAPIVersions
import com.movtery.zalithlauncher.game.addons.modloader.fabriclike.fabric.FabricVersions
import com.movtery.zalithlauncher.game.addons.modloader.fabriclike.legacyfabric.LegacyFabricAPIVersions
import com.movtery.zalithlauncher.game.addons.modloader.fabriclike.legacyfabric.LegacyFabricVersions
import com.movtery.zalithlauncher.game.addons.modloader.fabriclike.quilt.QuiltAPIVersions
import com.movtery.zalithlauncher.game.addons.modloader.fabriclike.quilt.QuiltVersions
import com.movtery.zalithlauncher.game.addons.modloader.forgelike.forge.ForgeVersion
import com.movtery.zalithlauncher.game.addons.modloader.forgelike.forge.ForgeVersions
import com.movtery.zalithlauncher.game.addons.modloader.forgelike.neoforge.NeoForgeVersions
import com.movtery.zalithlauncher.game.addons.modloader.fusion.FABRIC_API_PROJECT_ID
import com.movtery.zalithlauncher.game.addons.modloader.fusion.FusionBundle
import com.movtery.zalithlauncher.game.addons.modloader.fusion.FusionLoaderManager
import com.movtery.zalithlauncher.game.addons.modloader.fusion.FusionMode
import com.movtery.zalithlauncher.game.addons.modloader.modlike.ModVersion
import com.movtery.zalithlauncher.game.addons.modloader.optifine.OptiFineVersion
import com.movtery.zalithlauncher.game.addons.modloader.optifine.OptiFineVersions
import com.movtery.zalithlauncher.game.download.game.GameDownloadInfo
import com.movtery.zalithlauncher.game.version.installed.VersionsManager.isVersionExists
import com.movtery.zalithlauncher.game.versioninfo.MinecraftVersion
import com.movtery.zalithlauncher.ui.base.BaseScreen
import com.movtery.zalithlauncher.ui.components.AnimatedColumn
import com.movtery.zalithlauncher.ui.components.CheckChip
import com.movtery.zalithlauncher.ui.components.SimpleTextInputField
import com.movtery.zalithlauncher.ui.components.animated
import com.movtery.zalithlauncher.ui.components.rememberAnimatedContext
import com.movtery.zalithlauncher.ui.components.verticalScrollWithBar
import com.movtery.zalithlauncher.ui.screens.NestedNavKey
import com.movtery.zalithlauncher.ui.screens.NormalNavKey
import com.movtery.zalithlauncher.ui.screens.TitledNavKey
import com.movtery.zalithlauncher.ui.screens.content.elements.getGameVersionIconRes
import com.movtery.zalithlauncher.ui.screens.content.elements.isFilenameInvalid
import com.movtery.zalithlauncher.ui.theme.cardColor
import com.movtery.zalithlauncher.ui.theme.onCardColor
import com.movtery.zalithlauncher.utils.animation.getAnimateTween
import kotlinx.coroutines.cancel
import kotlinx.coroutines.launch

private class AddonsViewModel(
    private val gameVersion: String,
    private val loaderSupports: LoaderVerSupports
) : ViewModel() {
    val addonList = AddonList()
    val currentAddon = CurrentAddon()
    var refreshIcon by mutableStateOf(false)
        private set

    var fusionMode by mutableStateOf(FusionMode.NONE)
        private set
    var fusionLoading by mutableStateOf(true)
        private set
    var smartBundle by mutableStateOf<FusionBundle?>(null)
        private set
    var connectorBundle by mutableStateOf<FusionBundle?>(null)
        private set
    var kiltBundle by mutableStateOf<FusionBundle?>(null)
        private set
    private var pendingFusionBase: ModLoader? = null

    fun refreshIcon() {
        refreshIcon = !refreshIcon
    }

    fun reloadFusion() {
        if (!FusionLoaderManager.isModernMcVersion(gameVersion)) {
            fusionLoading = false
            smartBundle = null
            connectorBundle = null
            kiltBundle = null
            return
        }
        fusionLoading = true
        viewModelScope.launch {
            val conn = FusionLoaderManager.fetchConnectorBundle(gameVersion)
            val kilt = FusionLoaderManager.fetchKiltBundle(gameVersion)
            val smart = FusionLoaderManager.fetchSmartBundle(
                mcVersion = gameVersion,
                connectorBundle = conn,
                hasNeoForge = loaderSupports.isNeoForgeSupports,
                hasForge = true,
                hasFabric = loaderSupports.isFabricSupports
            )
            connectorBundle = conn
            kiltBundle = kilt
            smartBundle = smart
            fusionLoading = false
        }
    }

    private fun bundleFor(mode: FusionMode): FusionBundle? = when (mode) {
        FusionMode.SMART -> smartBundle
        FusionMode.CONNECTOR -> connectorBundle
        FusionMode.KILT -> kiltBundle
        FusionMode.NONE -> null
    }

    fun applyFusionMode(mode: FusionMode) {
        if (mode == FusionMode.NONE) {
            fusionMode = FusionMode.NONE
            pendingFusionBase = null
            return
        }
        val bundle = bundleFor(mode) ?: return
        if (!bundle.supported || bundle.baseLoader == null) return

        // 清除互斥加载器
        currentAddon.optifineVersion.value = null
        currentAddon.forgeVersion.value = null
        currentAddon.neoforgeVersion.value = null
        currentAddon.fabricVersion.value = null
        currentAddon.fabricAPIVersion.value = null
        currentAddon.legacyFabricVersion.value = null
        currentAddon.legacyFabricAPIVersion.value = null
        currentAddon.quiltVersion.value = null
        currentAddon.quiltAPIVersion.value = null

        fusionMode = mode
        pendingFusionBase = bundle.baseLoader
        tryAutoSelectFusionBase()
        refreshIcon()
    }

    fun tryAutoSelectFusionBase() {
        val target = pendingFusionBase ?: return
        when (target) {
            ModLoader.FORGE -> {
                val first = addonList.forgeList?.firstOrNull() ?: return
                currentAddon.forgeVersion.value = first
                currentAddon.updateIncompatibleState(ModLoader.FORGE, addonList)
                pendingFusionBase = null
                refreshIcon()
            }
            ModLoader.NEOFORGE -> {
                val first = addonList.neoforgeList?.firstOrNull() ?: return
                currentAddon.neoforgeVersion.value = first
                currentAddon.updateIncompatibleState(ModLoader.NEOFORGE, addonList)
                pendingFusionBase = null
                refreshIcon()
            }
            ModLoader.FABRIC -> {
                val first = addonList.fabricList?.firstOrNull() ?: return
                currentAddon.fabricVersion.value = first
                currentAddon.fabricAPIVersion.value = addonList.fabricAPIList?.firstOrNull()
                currentAddon.updateIncompatibleState(ModLoader.FABRIC, addonList)
                pendingFusionBase = null
                refreshIcon()
            }
            else -> pendingFusionBase = null
        }
    }

    fun buildExtraMods(): List<Pair<String, ModVersion>> {
        val bundle = bundleFor(fusionMode) ?: return emptyList()
        if (!bundle.supported) return emptyList()
        return bundle.mods.mapNotNull { entry ->
            if (fusionMode == FusionMode.KILT &&
                currentAddon.fabricAPIVersion.value != null &&
                entry.projectId == FABRIC_API_PROJECT_ID
            ) {
                null
            } else {
                entry.displayName to entry.modVersion
            }
        }
    }

    fun buildFusionMarkerJson(): String? {
        val bundle = bundleFor(fusionMode) ?: return null
        if (!bundle.supported) return null
        val actualMode = if (fusionMode == FusionMode.SMART && connectorBundle?.supported == true) {
            FusionMode.CONNECTOR
        } else {
            fusionMode
        }
        return FusionLoaderManager.buildMarkerJson(actualMode, gameVersion, bundle.baseLoader)
    }

    fun reloadOptiFine() = launchAddonReload(
        { currentAddon.optifineState = it },
        { OptiFineVersions.fetchOptiFineList(gameVersion = gameVersion) },
        { addonList.optifineList = it }
    )

    fun reloadForge() = launchAddonReload(
        { currentAddon.forgeState = it },
        { ForgeVersions.fetchForgeList(gameVersion) },
        {
            addonList.forgeList = it
            tryAutoSelectFusionBase()
        }
    )

    fun reloadNeoForge() = launchAddonReload(
        { currentAddon.neoforgeState = it },
        { NeoForgeVersions.fetchNeoForgeList(gameVersion = gameVersion) },
        {
            addonList.neoforgeList = it
            tryAutoSelectFusionBase()
        }
    )

    fun reloadFabric() = launchAddonReload(
        { currentAddon.fabricState = it },
        { FabricVersions.fetchFabricLoaderList(gameVersion) },
        {
            addonList.fabricList = it
            tryAutoSelectFusionBase()
        }
    )

    fun reloadFabricAPI() = launchAddonReload(
        { currentAddon.fabricAPIState = it },
        { FabricAPIVersions.fetchVersionList(gameVersion) },
        {
            addonList.fabricAPIList = it
            //检查用户是否已经选择了 Fabric Loader
            if (currentAddon.fabricVersion.value != null) {
                //如果已经选择，这里将会自动选择 Fabric API
                currentAddon.fabricAPIVersion.value = it?.firstOrNull()
            }
        }
    )

    fun reloadLegacyFabric() = launchAddonReload(
        { currentAddon.legacyFabricState = it },
        { LegacyFabricVersions.fetchFabricLoaderList(gameVersion) },
        { addonList.legacyFabricList = it }
    )

    fun reloadLegacyFabricAPI() = launchAddonReload(
        { currentAddon.legacyFabricAPIState = it },
        { LegacyFabricAPIVersions.fetchVersionList(gameVersion) },
        {
            addonList.legacyFabricAPIList = it
            //检查用户是否已经选择了 Legacy Fabric
            if (currentAddon.legacyFabricVersion.value != null) {
                //如果已经选择，这里将会自动选择 Legacy Fabric API
                currentAddon.legacyFabricAPIVersion.value = it?.firstOrNull()
            }
        }
    )

    fun reloadQuilt() = launchAddonReload(
        { currentAddon.quiltState = it },
        { QuiltVersions.fetchQuiltLoaderList(gameVersion) },
        { addonList.quiltList = it }
    )

    fun reloadQuiltAPI() = launchAddonReload(
        { currentAddon.quiltAPIState = it },
        { QuiltAPIVersions.fetchVersionList(gameVersion) },
        {
            addonList.quiltAPIList = it
            //检查用户是否已经选择了 Quilt Loader
            if (currentAddon.quiltVersion.value != null) {
                //如果已经选择，这里将会自动选择 Quilted Fabric API
                currentAddon.quiltAPIVersion.value = it?.firstOrNull()
            }
        }
    )

    private fun <T> launchAddonReload(
        updateState: (AddonState) -> Unit,
        fetch: suspend () -> T?,
        onSuccess: (T?) -> Unit
    ) {
        viewModelScope.launch {
            runWithState(updateState, fetch).also(onSuccess)
        }
    }

    init {
        reloadFusion()
        reloadOptiFine()
        reloadForge()
        if (loaderSupports.isNeoForgeSupports) {
            reloadNeoForge()
        }
        if (loaderSupports.isFabricSupports) {
            reloadFabric()
            reloadFabricAPI()
        }
        if (loaderSupports.isLegacyFabricSupports) {
            reloadLegacyFabric()
            reloadLegacyFabricAPI()
        }
        if (loaderSupports.isQuiltSupports) {
            reloadQuilt()
            reloadQuiltAPI()
        }
    }

    override fun onCleared() {
        viewModelScope.cancel()
    }
}

/**
 * 下载游戏页面（选择附加内容）
 * @param refreshErrorCheck 刷新版本名称错误检查
 */
@Composable
fun DownloadGameWithAddonScreen(
    mainScreenKey: TitledNavKey?,
    downloadScreenKey: TitledNavKey?,
    downloadGameScreenKey: TitledNavKey?,
    key: NormalNavKey.DownloadGame.Addons,
    refreshErrorCheck: Any? = null,
    onInstall: (GameDownloadInfo) -> Unit = {}
) {
    val loaderSupports = rememberLoaderVerSupports(key.gameVersion)

    val viewModel = viewModel(
        key = key.toString() + "_" + loaderSupports
    ) {
        AddonsViewModel(key.gameVersion, loaderSupports)
    }

    BaseScreen(
        listOf(
            Pair(NestedNavKey.Download::class.java, mainScreenKey),
            Pair(NestedNavKey.DownloadGame::class.java, downloadScreenKey),
            Pair(NormalNavKey.DownloadGame.Addons::class.java, downloadGameScreenKey)
        )
    ) { isVisible ->
        val animatedCtx = rememberAnimatedContext(isVisible = isVisible)

        Column(
            modifier = Modifier
                .fillMaxSize()
                .animated(animatedCtx)
        ) {
            ScreenHeader(
                modifier = Modifier
                    .fillMaxWidth()
                    .padding(horizontal = 12.dp),
                itemContainerColor = cardColor(),
                itemContentColor = onCardColor(),
                gameVersion = key.gameVersion,
                gameType = key.type,
                currentAddon = viewModel.currentAddon,
                refreshIcon = viewModel.refreshIcon,
                refreshErrorCheck = refreshErrorCheck,
                onInstall = { customVersionName ->
                    onInstall(
                        GameDownloadInfo(
                            gameVersion = key.gameVersion,
                            customVersionName = customVersionName,
                            optifine = viewModel.currentAddon.optifineVersion.value,
                            forge = viewModel.currentAddon.forgeVersion.value,
                            neoforge = viewModel.currentAddon.neoforgeVersion.value
                                .takeIf { loaderSupports.isNeoForgeSupports },
                            fabric = viewModel.currentAddon.fabricVersion.value
                                .takeIf { loaderSupports.isFabricSupports },
                            fabricAPI = viewModel.currentAddon.fabricAPIVersion.value
                                .takeIf { loaderSupports.isFabricSupports },
                            legacyFabric = viewModel.currentAddon.legacyFabricVersion.value
                                .takeIf { loaderSupports.isLegacyFabricSupports },
                            legacyFabricAPI = viewModel.currentAddon.legacyFabricAPIVersion.value
                                .takeIf { loaderSupports.isLegacyFabricSupports },
                            quilt = viewModel.currentAddon.quiltVersion.value
                                .takeIf { loaderSupports.isQuiltSupports },
                            quiltAPI = viewModel.currentAddon.quiltAPIVersion.value
                                .takeIf { loaderSupports.isQuiltSupports },
                            extraMods = viewModel.buildExtraMods(),
                            fusionMarkerJson = viewModel.buildFusionMarkerJson()
                        )
                    )
                }
            )

            AnimatedColumn(
                modifier = Modifier
                    .padding(horizontal = 12.dp)
                    .verticalScrollWithBar(state = rememberScrollState()),
                isVisible = isVisible
            ) {
                var loaderFilter by remember { mutableStateOf(0) }
                val isModernVersion = remember(key.gameVersion) {
                    FusionLoaderManager.isModernMcVersion(key.gameVersion)
                }

                AnimatedItem { ctx ->
                    Row(
                        modifier = Modifier
                            .fillMaxWidth()
                            .horizontalScroll(rememberScrollState())
                            .animated(ctx)
                            .padding(vertical = 6.dp),
                        horizontalArrangement = Arrangement.spacedBy(8.dp)
                    ) {
                        CheckChip(
                            selected = loaderFilter == 0,
                            onClick = { loaderFilter = 0 },
                            label = { Text(stringResource(R.string.download_game_addon_quad)) }
                        )
                        if (isModernVersion) {
                            CheckChip(
                                selected = loaderFilter == 6,
                                onClick = { loaderFilter = 6 },
                                label = { Text(stringResource(R.string.download_game_addon_fusion)) }
                            )
                        }
                        CheckChip(
                            selected = loaderFilter == 1,
                            onClick = { loaderFilter = 1 },
                            label = { Text(ModLoader.FORGE.displayName) }
                        )
                        if (loaderSupports.isNeoForgeSupports) {
                            CheckChip(
                                selected = loaderFilter == 2,
                                onClick = { loaderFilter = 2 },
                                label = { Text(ModLoader.NEOFORGE.displayName) }
                            )
                        }
                        if (loaderSupports.isFabricSupports) {
                            CheckChip(
                                selected = loaderFilter == 3,
                                onClick = { loaderFilter = 3 },
                                label = { Text(ModLoader.FABRIC.displayName) }
                            )
                        }
                        if (loaderSupports.isQuiltSupports) {
                            CheckChip(
                                selected = loaderFilter == 4,
                                onClick = { loaderFilter = 4 },
                                label = { Text(ModLoader.QUILT.displayName) }
                            )
                        }
                        CheckChip(
                            selected = loaderFilter == 5,
                            onClick = { loaderFilter = 5 },
                            label = { Text(stringResource(R.string.download_game_addon_derived)) }
                        )
                    }
                }

                Spacer(Modifier)

                if (isModernVersion && (loaderFilter == 0 || loaderFilter == 6)) {
                    AnimatedItem { ctx ->
                        FusionSection(
                            modifier = Modifier
                                .fillMaxWidth()
                                .animated(ctx)
                                .padding(bottom = 10.dp),
                            fusionMode = viewModel.fusionMode,
                            fusionLoading = viewModel.fusionLoading,
                            smartBundle = viewModel.smartBundle,
                            connectorBundle = viewModel.connectorBundle,
                            kiltBundle = viewModel.kiltBundle,
                            onSelectMode = { viewModel.applyFusionMode(it) },
                            onRetry = { viewModel.reloadFusion() }
                        )
                    }
                }

                if (loaderFilter == 0 || loaderFilter == 1) {
                AnimatedItem { ctx ->
                    OptiFineList(
                        modifier = Modifier.animated(ctx),
                        currentAddon = viewModel.currentAddon,
                        onValueChanged = { viewModel.refreshIcon() },
                        addonList = viewModel.addonList
                    ) { viewModel.reloadOptiFine() }
                }
                }

                if (loaderFilter == 0 || loaderFilter == 1) {
                AnimatedItem { ctx ->
                    ForgeList(
                        modifier = Modifier.animated(ctx),
                        currentAddon = viewModel.currentAddon,
                        onValueChanged = { viewModel.refreshIcon() },
                        addonList = viewModel.addonList
                    ) { viewModel.reloadForge() }
                }
                }

                if (loaderSupports.isNeoForgeSupports && (loaderFilter == 0 || loaderFilter == 2)) {
                    AnimatedItem { ctx ->
                        NeoForgeList(
                            modifier = Modifier.animated(ctx),
                            currentAddon = viewModel.currentAddon,
                            onValueChanged = { viewModel.refreshIcon() },
                            addonList = viewModel.addonList
                        ) { viewModel.reloadNeoForge() }
                    }
                }

                if (loaderSupports.isFabricSupports && (loaderFilter == 0 || loaderFilter == 3)) {
                    AnimatedItem { ctx ->
                        Column(
                            modifier = Modifier
                                .fillMaxWidth()
                                .animated(ctx),
                        ) {
                            val isFabricAPIWarning =
                                viewModel.currentAddon.fabricVersion.value != null &&
                                        viewModel.currentAddon.fabricAPIState == AddonState.None &&
                                        !viewModel.addonList.fabricAPIList.isNullOrEmpty() &&
                                        viewModel.currentAddon.fabricAPIVersion.value == null

                            AnimatedVisibility(
                                visible = isFabricAPIWarning
                            ) {
                                AddonWarningItem(
                                    modifier = Modifier.padding(bottom = 12.dp),
                                    text = stringResource(
                                        R.string.download_game_addon_warning_api,
                                        ModLoader.FABRIC_API.displayName
                                    )
                                )
                            }

                            FabricList(
                                modifier = Modifier.fillMaxWidth(),
                                currentAddon = viewModel.currentAddon,
                                onValueChanged = { version ->
                                    viewModel.refreshIcon()
                                    //如果用户手动选择了 Fabric
                                    if (version != null) {
                                        //这里将会自动选择最新的 Fabric API
                                        val lastAPIVersion =
                                            viewModel.addonList.fabricAPIList?.firstOrNull()
                                        viewModel.currentAddon.fabricAPIVersion.value = lastAPIVersion
                                    }
                                },
                                addonList = viewModel.addonList
                            ) { viewModel.reloadFabric() }
                        }
                    }

                    AnimatedItem { ctx ->
                        FabricAPIList(
                            modifier = Modifier.animated(ctx),
                            currentAddon = viewModel.currentAddon,
                            onValueChanged = { viewModel.refreshIcon() },
                            addonList = viewModel.addonList
                        ) { viewModel.reloadFabricAPI() }
                    }
                }

                if (loaderSupports.isLegacyFabricSupports && (loaderFilter == 0 || loaderFilter == 3)) {
                    AnimatedItem { ctx ->
                        Column(
                            modifier = Modifier
                                .fillMaxWidth()
                                .animated(ctx),
                        ) {
                            val isFabricAPIWarning =
                                viewModel.currentAddon.legacyFabricVersion.value != null &&
                                        viewModel.currentAddon.legacyFabricAPIState == AddonState.None &&
                                        !viewModel.addonList.legacyFabricAPIList.isNullOrEmpty() &&
                                        viewModel.currentAddon.legacyFabricAPIVersion.value == null

                            AnimatedVisibility(
                                visible = isFabricAPIWarning
                            ) {
                                AddonWarningItem(
                                    modifier = Modifier.padding(bottom = 12.dp),
                                    text = stringResource(
                                        R.string.download_game_addon_warning_api,
                                        ModLoader.LEGACY_FABRIC_API.displayName
                                    )
                                )
                            }

                            LegacyFabricList(
                                modifier = Modifier.fillMaxWidth(),
                                currentAddon = viewModel.currentAddon,
                                onValueChanged = { version ->
                                    viewModel.refreshIcon()
                                    //如果用户手动选择了 Legacy Fabric
                                    if (version != null) {
                                        //这里将会自动选择最新的 Legacy Fabric API
                                        val lastAPIVersion =
                                            viewModel.addonList.legacyFabricAPIList?.firstOrNull()
                                        viewModel.currentAddon.legacyFabricAPIVersion.value = lastAPIVersion
                                    }
                                },
                                addonList = viewModel.addonList
                            ) { viewModel.reloadLegacyFabric() }
                        }
                    }

                    AnimatedItem { ctx ->
                        LegacyFabricAPIList(
                            modifier = Modifier.animated(ctx),
                            currentAddon = viewModel.currentAddon,
                            onValueChanged = { viewModel.refreshIcon() },
                            addonList = viewModel.addonList
                        ) { viewModel.reloadLegacyFabricAPI() }
                    }
                }

                if (loaderSupports.isQuiltSupports && (loaderFilter == 0 || loaderFilter == 4)) {
                    AnimatedItem { ctx ->
                        Column(
                            modifier = Modifier
                                .fillMaxWidth()
                                .animated(ctx),
                        ) {
                            val isQuiltAPIWarning =
                                viewModel.currentAddon.quiltVersion.value != null &&
                                        viewModel.currentAddon.quiltAPIState == AddonState.None &&
                                        !viewModel.addonList.quiltAPIList.isNullOrEmpty() &&
                                        viewModel.currentAddon.quiltAPIVersion.value == null

                            AnimatedVisibility(
                                visible = isQuiltAPIWarning
                            ) {
                                AddonWarningItem(
                                    modifier = Modifier.padding(bottom = 12.dp),
                                    text = stringResource(
                                        R.string.download_game_addon_warning_api,
                                        ModLoader.QUILT_API.displayName
                                    )
                                )
                            }

                            QuiltList(
                                modifier = Modifier.fillMaxWidth(),
                                currentAddon = viewModel.currentAddon,
                                onValueChanged = { version ->
                                    viewModel.refreshIcon()
                                    //如果用户手动选择了 Quilt
                                    if (version != null) {
                                        //这里将会自动选择最新的 Quilted Fabric API
                                        val lastAPIVersion =
                                            viewModel.addonList.quiltAPIList?.firstOrNull()
                                        viewModel.currentAddon.quiltAPIVersion.value = lastAPIVersion
                                    }
                                },
                                addonList = viewModel.addonList
                            ) { viewModel.reloadQuilt() }
                        }
                    }

                    AnimatedItem { ctx ->
                        QuiltAPIList(
                            modifier = Modifier.animated(ctx),
                            currentAddon = viewModel.currentAddon,
                            onValueChanged = { viewModel.refreshIcon() },
                            addonList = viewModel.addonList
                        ) { viewModel.reloadQuiltAPI() }
                    }
                }

                if (loaderFilter == 5) {
                    AnimatedItem { ctx ->
                        Column(
                            modifier = Modifier
                                .fillMaxWidth()
                                .animated(ctx)
                                .padding(bottom = 12.dp),
                            verticalArrangement = Arrangement.spacedBy(6.dp)
                        ) {
                            Text(
                                text = stringResource(R.string.download_game_addon_derived_title),
                                style = MaterialTheme.typography.titleSmall
                            )
                            Text(
                                text = stringResource(R.string.download_game_addon_derived_cleanroom),
                                style = MaterialTheme.typography.bodySmall
                            )
                            Text(
                                text = stringResource(R.string.download_game_addon_derived_fabric),
                                style = MaterialTheme.typography.bodySmall
                            )
                            Text(
                                text = stringResource(R.string.download_game_addon_derived_quilt),
                                style = MaterialTheme.typography.bodySmall
                            )
                        }
                    }
                }

                Spacer(Modifier)
            }
        }
    }
}

@Composable
private fun ScreenHeader(
    modifier: Modifier = Modifier,
    itemContainerColor: Color,
    itemContentColor: Color,
    gameVersion: String,
    gameType: MinecraftVersion.Type,
    currentAddon: CurrentAddon,
    refreshIcon: Any? = null,
    refreshErrorCheck: Any? = null,
    onInstall: (String) -> Unit = {}
) {
    Column(modifier = modifier) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            Spacer(modifier = Modifier.width(8.dp))

            VersionIconPreview(
                modifier = Modifier.size(28.dp),
                currentAddon = currentAddon,
                gameType = gameType,
                refreshIcon = refreshIcon
            )

            var nameValue by remember { mutableStateOf(gameVersion) }
            //用户是否对版本名称进行过编辑
            var editedByUser by remember { mutableStateOf(false) }

            AutoChangeVersionName(
                gameVersion = gameVersion,
                currentAddon = currentAddon,
                editedByUser = editedByUser,
                changeValue = {
                    nameValue = it
                }
            )

            val emptyError = stringResource(R.string.generic_cannot_empty)
            val existsError = stringResource(R.string.versions_manage_install_exists)

            val filenameInvalidMessage = key(nameValue) {
                isFilenameInvalid(nameValue)
            }
            //目标版本已存在时，阻止安装
            val isVersionExists = remember(nameValue, refreshErrorCheck) {
                isVersionExists(nameValue, true)
            }

            val isError = remember(nameValue, refreshErrorCheck) {
                nameValue.isEmpty() || filenameInvalidMessage != null || isVersionExists
            }

            Spacer(modifier = Modifier.width(12.dp))

            Column(
                modifier = Modifier
                    .weight(1f)
                    .padding(vertical = 8.dp)
                    .animateContentSize(animationSpec = getAnimateTween())
            ) {
                SimpleTextInputField(
                    modifier = Modifier
                        .fillMaxWidth()
                        .padding(all = 4.dp),
                    value = nameValue,
                    onValueChange = {
                        nameValue = it
                        if (!editedByUser) {
                            //用户已经对版本名称进行了编辑
                            editedByUser = true
                        }
                    },
                    color = itemContainerColor,
                    contentColor = itemContentColor,
                    singleLine = true,
                    hint = {
                        Text(
                            text = stringResource(R.string.download_game_version_name),
                            style = TextStyle(color = itemContentColor).copy(fontSize = 12.sp)
                        )
                    }
                )

                if (isError) {
                    val message = filenameInvalidMessage
                        ?: (if (isVersionExists) existsError else emptyError)

                    Text(
                        modifier = Modifier
                            .fillMaxWidth()
                            .padding(horizontal = 8.dp),
                        text = message,
                        color = MaterialTheme.colorScheme.error,
                        style = MaterialTheme.typography.labelMedium
                    )
                }
            }

            IconButton(
                onClick = {
                    if (!isError) {
                        onInstall(nameValue)
                    }
                }
            ) {
                Icon(
                    painter = painterResource(R.drawable.ic_download_2_filled),
                    contentDescription = stringResource(R.string.download_install)
                )
            }
        }

        HorizontalDivider(
            modifier = Modifier.fillMaxWidth(),
            color = MaterialTheme.colorScheme.onSurface.copy(alpha = 0.3f)
        )
    }
}

@Composable
private fun VersionIconPreview(
    modifier: Modifier = Modifier,
    currentAddon: CurrentAddon,
    gameType: MinecraftVersion.Type,
    refreshIcon: Any? = null
) {
    val iconRes = remember(refreshIcon, gameType) {
        when {
            currentAddon.optifineVersion.value != null && currentAddon.forgeVersion.value != null -> R.drawable.img_anvil //OptiFine & Forge 同时选择
            currentAddon.optifineVersion.value != null -> R.drawable.img_loader_optifine
            currentAddon.forgeVersion.value != null -> R.drawable.img_anvil
            currentAddon.neoforgeVersion.value != null -> R.drawable.img_loader_neoforge
            currentAddon.fabricVersion.value != null -> R.drawable.img_loader_fabric
            currentAddon.legacyFabricVersion.value != null -> R.drawable.img_loader_legacy_fabric
            currentAddon.quiltVersion.value != null -> R.drawable.img_loader_quilt
            else -> getGameVersionIconRes(gameType)
        }
    }

    Image(
        modifier = modifier,
        painter = painterResource(id = iconRes),
        contentDescription = null
    )
}

/**
 * 根据当前已选择的Addon，自动修改版本名称
 * @param editedByUser 版本名称是否已被用户修改，如果用户已经修改过版本名称，则阻止自动修改
 */
@Composable
private fun AutoChangeVersionName(
    gameVersion: String,
    currentAddon: CurrentAddon,
    editedByUser: Boolean,
    changeValue: (String) -> Unit = {}
) {
    LaunchedEffect(
        currentAddon.optifineVersion.value,
        currentAddon.forgeVersion.value,
        currentAddon.neoforgeVersion.value,
        currentAddon.fabricVersion.value,
        currentAddon.legacyFabricVersion.value,
        currentAddon.quiltVersion.value,
    ) {
        if (editedByUser) return@LaunchedEffect

        fun formatModloader(name: String, version: String) = "$name $version"
        fun formatOptiFine(optifine: OptiFineVersion) = formatModloader(ModLoader.OPTIFINE.displayName, optifine.realVersion)
        fun formatForge(forge: ForgeVersion) = formatModloader(ModLoader.FORGE.displayName, forge.versionName)

        val modloaderValue = buildString {
            with(currentAddon) {
                when {
                    optifineVersion.value != null && forgeVersion.value != null -> {
                        append(formatForge(forgeVersion.value!!))
                        append('-')
                        append(formatOptiFine(optifineVersion.value!!))
                    }
                    optifineVersion.value != null -> append(formatOptiFine(optifineVersion.value!!))
                    forgeVersion.value != null -> append(formatForge(forgeVersion.value!!))
                    neoforgeVersion.value != null -> append(formatModloader(ModLoader.NEOFORGE.displayName, neoforgeVersion.value!!.versionName))
                    fabricVersion.value != null -> append(formatModloader(ModLoader.FABRIC.displayName, fabricVersion.value!!.version))
                    legacyFabricVersion.value != null -> append(formatModloader(ModLoader.LEGACY_FABRIC.displayName, legacyFabricVersion.value!!.version))
                    quiltVersion.value != null -> append(formatModloader(ModLoader.QUILT.displayName, quiltVersion.value!!.version))
                    else -> {
                        changeValue(gameVersion)
                        return@LaunchedEffect
                    }
                }
            }
        }

        changeValue("$gameVersion $modloaderValue")
    }
}

@Composable
private fun FusionSection(
    modifier: Modifier = Modifier,
    fusionMode: FusionMode,
    fusionLoading: Boolean,
    smartBundle: FusionBundle?,
    connectorBundle: FusionBundle?,
    kiltBundle: FusionBundle?,
    onSelectMode: (FusionMode) -> Unit,
    onRetry: () -> Unit
) {
    Surface(
        modifier = modifier,
        shape = RoundedCornerShape(22.dp),
        color = cardColor().copy(alpha = 0.94f),
        contentColor = onCardColor()
    ) {
        Column(
            modifier = Modifier
                .fillMaxWidth()
                .padding(horizontal = 16.dp, vertical = 14.dp),
            verticalArrangement = Arrangement.spacedBy(8.dp)
        ) {
            Text(
                text = stringResource(R.string.download_game_addon_fusion_title),
                style = MaterialTheme.typography.titleSmall,
                fontWeight = FontWeight.Bold
            )
            Text(
                text = stringResource(R.string.download_game_addon_fusion_desc),
                style = MaterialTheme.typography.bodySmall,
                color = onCardColor().copy(alpha = 0.78f)
            )

            if (fusionLoading) {
                Text(
                    text = stringResource(R.string.download_game_addon_fusion_loading),
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.primary
                )
            } else {
                Row(
                    modifier = Modifier
                        .fillMaxWidth()
                        .horizontalScroll(rememberScrollState()),
                    horizontalArrangement = Arrangement.spacedBy(8.dp)
                ) {
                    val smartReady = smartBundle?.supported == true
                    val connReady = connectorBundle?.supported == true
                    val kiltReady = kiltBundle?.supported == true

                    if (fusionMode == FusionMode.SMART) {
                        OutlinedButton(
                            onClick = { onSelectMode(FusionMode.NONE) },
                            shape = RoundedCornerShape(16.dp)
                        ) {
                            Text(stringResource(R.string.download_game_addon_fusion_disable))
                        }
                    } else {
                        Button(
                            onClick = { onSelectMode(FusionMode.SMART) },
                            enabled = smartReady,
                            shape = RoundedCornerShape(16.dp)
                        ) {
                            Text(stringResource(R.string.download_game_addon_fusion_enable_smart))
                        }
                    }

                    if (fusionMode == FusionMode.CONNECTOR) {
                        OutlinedButton(
                            onClick = { onSelectMode(FusionMode.NONE) },
                            shape = RoundedCornerShape(16.dp)
                        ) {
                            Text(stringResource(R.string.download_game_addon_fusion_disable))
                        }
                    } else {
                        OutlinedButton(
                            onClick = { onSelectMode(FusionMode.CONNECTOR) },
                            enabled = connReady,
                            shape = RoundedCornerShape(16.dp)
                        ) {
                            Text(stringResource(R.string.download_game_addon_fusion_enable_connector))
                        }
                    }

                    if (fusionMode == FusionMode.KILT) {
                        OutlinedButton(
                            onClick = { onSelectMode(FusionMode.NONE) },
                            shape = RoundedCornerShape(16.dp)
                        ) {
                            Text(stringResource(R.string.download_game_addon_fusion_disable))
                        }
                    } else {
                        OutlinedButton(
                            onClick = { onSelectMode(FusionMode.KILT) },
                            enabled = kiltReady,
                            shape = RoundedCornerShape(16.dp)
                        ) {
                            Text(stringResource(R.string.download_game_addon_fusion_enable_kilt))
                        }
                    }

                    if (connectorBundle?.error != null || kiltBundle?.error != null) {
                        OutlinedButton(
                            onClick = onRetry,
                            shape = RoundedCornerShape(16.dp)
                        ) {
                            Text(stringResource(R.string.download_game_addon_fusion_retry))
                        }
                    }
                }

                FusionStatusSummary(
                    title = "全版本智能融合",
                    bundle = smartBundle,
                    active = fusionMode == FusionMode.SMART
                )
                FusionStatusSummary(
                    title = "Sinytra Connector",
                    bundle = connectorBundle,
                    active = fusionMode == FusionMode.CONNECTOR
                )
                FusionStatusSummary(
                    title = "Kilt",
                    bundle = kiltBundle,
                    active = fusionMode == FusionMode.KILT
                )
            }
        }
    }
}

@Composable
private fun FusionStatusSummary(
    title: String,
    bundle: FusionBundle?,
    active: Boolean
) {
    if (bundle == null) return
    val text = when {
        bundle.supported -> {
            val base = stringResource(
                R.string.download_game_addon_fusion_base,
                bundle.baseLoader?.displayName ?: ""
            )
            val modsText = if (bundle.mods.isEmpty()) {
                "启动前自动换端"
            } else {
                bundle.mods.joinToString(" + ") { "${it.displayName} ${it.modVersion.displayName}" }
            }
            val prefix = if (active) "✓ " else ""
            "$prefix$title（$base）：$modsText"
        }
        bundle.error != null -> "$title：" + stringResource(R.string.download_game_addon_fusion_error, bundle.error)
        else -> "$title：${bundle.note ?: stringResource(R.string.download_game_addon_fusion_unavailable)}"
    }
    Text(
        text = text,
        style = MaterialTheme.typography.bodySmall,
        color = if (active) MaterialTheme.colorScheme.primary else onCardColor().copy(alpha = 0.72f)
    )
    if (active && !bundle.note.isNullOrBlank()) {
        Text(
            text = bundle.note,
            style = MaterialTheme.typography.labelSmall,
            color = onCardColor().copy(alpha = 0.75f)
        )
    }
}