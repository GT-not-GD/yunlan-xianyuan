# 本地预览测试指南（卡牌底座原型 v1）

> 测的是原型副本 `prototypes/card-base-v1/index.html`，不是正式主页。
> 纯静态单文件 + 相对路径图片，**零依赖、免构建**。

## 方式 A：下载解压，双击打开（最简单）

1. 打开分支下载页（把分支名换成你要测的分支）：
   `https://github.com/GT-not-GD/yunlan-xianyuan/archive/refs/heads/arena/44157567-yunlan-xianyuan.zip`
2. 解压后，双击 `prototypes/card-base-v1/index.html`（用 Chrome / Edge / Firefox 打开）
3. 页面里的立绘走相对路径（`../../assets/char/`、`styles/`），**必须保持解压后的目录结构**，不要把 index.html 单独拷走

## 方式 B：本地服务器（推荐，最接近正式环境）

在仓库根目录执行（不用装任何东西，Python 自带）：

```bash
git clone https://github.com/GT-not-GD/yunlan-xianyuan.git
cd yunlan-xianyuan
git checkout arena/44157567-yunlan-xianyuan
python -m http.server 8000
```

> Windows 若 `python` 不可用，改用 `py -m http.server 8000`；macOS / Linux 用 `python3 -m http.server 8000`。

然后浏览器打开：

```
http://localhost:8000/prototypes/card-base-v1/index.html
```

看完按 `Ctrl + C` 停掉服务器。合成预览页同理：
`http://localhost:8000/prototypes/card-base-v1/composite-preview.html`

## 方式 C：VS Code

打开仓库文件夹 → 装扩展「Live Server」→ 右键 `prototypes/card-base-v1/index.html` → Open with Live Server。

## 验证清单

- [ ] **hover 3D 倾斜**：鼠标在卡面上慢慢移动，本地浏览器 JS 正常时应是**连续平滑跟随**倾斜（不是工作台里 5×5 分格跳格）；移到四角角度最大
- [ ] 光泽团 + 全息彩虹膜随鼠标位置移动；移出卡面后卡片回正
- [ ] 右侧关掉「hover 3D鉴赏」开关 → 倾斜与闪光消失（验证开关有效）
- [ ] 切角色（01–10）、拉好感滑杆（看人设/结局名解锁、稀有度星）、切「定版 · 水彩瀑布崖」立绘
- [ ] 浏览器缓存没更新时按 `Ctrl + F5` 强刷

## 常见问题

| 现象 | 原因 / 处理 |
|---|---|
| 立绘 404 / 白图 | 把 index.html 单独拷走了，相对路径断裂 → 保持整个仓库目录结构，或用方式 B 起服务器 |
| 页面是旧版 | 浏览器缓存 → `Ctrl + F5` 强刷，或换无痕窗口 |
| 倾斜只有分格跳变、没有连续跟随 | JS 被拦截时走 CSS 5×5 分区兜底（正常）；本地 Chrome/Edge 应为连续跟随 |
| `python` 命令找不到 | Windows 用 `py`，或去 python.org 安装并勾选 Add to PATH |
