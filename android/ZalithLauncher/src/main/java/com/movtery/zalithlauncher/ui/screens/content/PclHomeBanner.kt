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

package com.movtery.zalithlauncher.ui.screens.content

import android.widget.Toast
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.produceState
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.movtery.zalithlauncher.R
import com.movtery.zalithlauncher.ui.screens.content.elements.BuiltinAssets

/**
 * fork.18-beta：与 Windows 端主页一模一样的「学园事务局」横幅，
 * 渐变 #1E4FA8 → #2E6BE6 → #4FC3F7 + 右侧看板娘，点看板娘会蹦出一句台词。
 * fork.19：看板娘位图改为后台降采样解码并缓存（与壁纸共用 BuiltinAssets），切页面不再卡顿；圆角加大。
 * fork.22：异步解码失败时自动回退到 painterResource，确保 ColorOS 14 等 ROM 上也能正常显示。
 */
@Composable
fun PclHomeBanner(
    modifier: Modifier = Modifier
) {
    val context = LocalContext.current
    val mascotLines = remember {
        arrayOf(
            "老师，今天也要好好启动游戏哦～",
            "百宝箱里的东西都可以放心点，不会弄坏存档的。",
            "存档保护打开了吗？没开的话，现在去启动设置里勾一下。",
            "卡顿的话，先试试帧率深度加速，再考虑换电脑也不迟。",
            "老师又在翻百宝箱了，是不是该去写作业了？",
            "下载慢的话，用「测一下三个节点的延迟」挑个最快的。",
            "阿罗娜会一直在这里陪老师启动游戏的。",
            "崩了就打包诊断日志，别只截图，日志里什么都有。",
            "内存别给太满哦，留一点给系统，老师。",
            "偷偷告诉老师：最近启动记录里能看到你昨天几点睡的呢。"
        )
    }

    var loadFailed by remember { mutableStateOf(false) }
    val mascot by produceState<ImageBitmap?>(
        initialValue = BuiltinAssets.peek(R.drawable.ba_mascot_stand),
        key1 = Unit
    ) {
        if (value == null) {
            val loaded = BuiltinAssets.load(
                context = context,
                resId = R.drawable.ba_mascot_stand,
                maxSize = BuiltinAssets.MASCOT_MAX_SIZE
            )
            value = loaded
            loadFailed = loaded == null
        }
    }

    val mascotModifier = Modifier
        .padding(end = 26.dp)
        .offset(y = 30.dp)
        .height(140.dp)
        .clickable {
            Toast.makeText(context, mascotLines.random(), Toast.LENGTH_SHORT).show()
        }

    Box(
        modifier = modifier
            .fillMaxWidth()
            .height(108.dp)
            .clip(RoundedCornerShape(20.dp))
            .background(
                Brush.linearGradient(
                    listOf(
                        Color(0xFF1E4FA8),
                        Color(0xFF2E6BE6),
                        Color(0xFF4FC3F7)
                    )
                )
            )
    ) {
        Column(
            modifier = Modifier
                .align(Alignment.CenterStart)
                .padding(start = 24.dp)
        ) {
            Text(
                text = stringResource(R.string.pcl_banner_title),
                color = Color.White,
                fontSize = 23.sp,
                fontWeight = FontWeight.Bold
            )
            Spacer(modifier = Modifier.height(7.dp))
            Text(
                text = stringResource(R.string.pcl_banner_subtitle),
                color = Color.White.copy(alpha = 0.8f),
                fontSize = 12.sp
            )
        }
        val bmp = mascot
        if (bmp != null) {
            Image(
                bitmap = bmp,
                contentDescription = stringResource(R.string.pcl_banner_title),
                modifier = mascotModifier.align(Alignment.BottomEnd),
                contentScale = ContentScale.Fit
            )
        } else if (loadFailed) {
            Image(
                painter = painterResource(R.drawable.ba_mascot_stand),
                contentDescription = stringResource(R.string.pcl_banner_title),
                modifier = mascotModifier.align(Alignment.BottomEnd),
                contentScale = ContentScale.Fit
            )
        }
    }
}
