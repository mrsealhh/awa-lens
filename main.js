// H5 bootstrap: create the .NET WebAssembly runtime and start the shared AwAUI app.
// A warm-paper splash overlay stays visible until the runtime has been initialized and
// two animation frames have passed, so the first load never stares at a blank canvas.
import { createAwAuiRuntime } from './_content/AwAUI.Browser/awaui-boot.js';

const splash = document.getElementById('splash');
const hint = document.getElementById('splash-hint');
let hidden = false;

function hideSplash() {
    if (hidden) return;
    hidden = true;
    if (!splash) return;
    splash.classList.add('splash-hidden');
    window.setTimeout(() => splash.remove(), 500);
}

function showBootError(error) {
    hidden = false;
    if (!splash) return;
    splash.classList.remove('splash-hidden');
    if (hint) {
        hint.classList.add('error');
        hint.textContent = '加载失败：' + (error && error.message ? error.message : '请检查网络后重试');
    }
}

const slowTimer = window.setTimeout(() => {
    if (!hidden && hint && !hint.classList.contains('error')) {
        hint.textContent = '网络较慢，仍在下载 WebAssembly 运行时（首次加载约十余 MB）…';
    }
}, 7000);

function readStartArgs() {
    // 支持分享链接直达视图：?sample=orders&tab=pivot&chart=pie&dark=1
    const q = new URLSearchParams(window.location.search);
    const args = [];
    const add = (key, flag) => {
        const v = q.get(key);
        if (v) args.push(flag, v);
    };
    add('sample', '--sample');
    add('tab', '--tab');
    add('chart', '--chart');
    add('topn', '--topn');
    add('trendMode', '--trend-mode');
    add('trendGrain', '--trend-grain');
    add('trendNormalize', '--trend-normalize');
    add('trendAlign', '--trend-align');
    add('trendDays', '--trend-days');
    if (q.get('dark') === '1' || q.get('theme') === 'dark') args.push('--dark');
    if (q.get('light') === '1' || q.get('theme') === 'light') args.push('--light');
    return args;
}

try {
    const runtime = await createAwAuiRuntime();
    const config = runtime.getConfig();
    await runtime.runMain(config.mainAssemblyName, readStartArgs());
    window.clearTimeout(slowTimer);
    document.documentElement.dataset.awauiReady = '1';
    // Give the native canvas host a couple of frames to present the first scene.
    window.requestAnimationFrame(() => window.requestAnimationFrame(hideSplash));
    window.setTimeout(hideSplash, 1800);
} catch (error) {
    window.clearTimeout(slowTimer);
    showBootError(error);
    console.error('[AwaLens] boot failed', error);
}
