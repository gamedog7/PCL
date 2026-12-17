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

package com.movtery.zalithlauncher.setting.enums

import com.movtery.zalithlauncher.R

/**
 * 内置学园壁纸（fork.18-beta：与 Windows 端内置的六张学园壁纸一一对应）
 */
enum class LauncherWallpaper(val textRes: Int, val drawableRes: Int) {
    Off(R.string.wallpaper_off, 0),
    Wall1(R.string.wallpaper_wall1, R.drawable.ba_wall1),
    Wall2(R.string.wallpaper_wall2, R.drawable.ba_wall2),
    Wall3(R.string.wallpaper_wall3, R.drawable.ba_wall3),
    Wall4(R.string.wallpaper_wall4, R.drawable.ba_wall4),
    Wall5(R.string.wallpaper_wall5, R.drawable.ba_wall5),
    Wall6(R.string.wallpaper_wall6, R.drawable.ba_wall6);

    companion object {
        /** 可参与轮播的六张壁纸，顺序与 Windows 端一致 */
        val rotation: List<LauncherWallpaper> = listOf(Wall1, Wall2, Wall3, Wall4, Wall5, Wall6)
    }
}
