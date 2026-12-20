"use strict";

/**
 * Unity3DTemplate FairyGUI 自动化插件。
 *
 * 编辑器打开工程后，本插件轮询 <工程>/.agent/fgui-request.json；
 * 收到请求后执行源包刷新、全量或选包发布，并把结果写入
 * <工程>/.agent/fgui-result.json。请求文件由
 * .opencode/skills/fairygui-dev/scripts/publish_fgui.py 生成。
 *
 * 免费版 FairyGUI-Editor 的 -batchmode 发布会要求 Pro 授权，
 * 因此这里使用与编辑器“发布”按钮相同的 PublishHandler。
 */

const FairyEditor = CS.FairyEditor;
const puerts = require("puerts");
const App = FairyEditor.App;
const FS = CS.System.IO.File;
const Path = CS.System.IO.Path;
const Directory = CS.System.IO.Directory;

const VERSION = "1.0.0";
const AGENT_FOLDER = ".agent";
const REQUEST_FILE = "fgui-request.json";
const RESULT_FILE = "fgui-result.json";
const HEARTBEAT_FILE = "fgui-plugin.json";
const HEARTBEAT_INTERVAL = 30;

let busy = false;
let frame = 0;
let lastHeartbeatFrame = -1;

function log(message) {
    try {
        if (App.consoleView) App.consoleView.Log("[fgui-automation] " + message);
    } catch (ignored) {
    }
}

function warn(message) {
    try {
        if (App.consoleView) App.consoleView.LogWarning("[fgui-automation] " + message);
    } catch (ignored) {
        log(message);
    }
}

function error(message) {
    try {
        if (App.consoleView) App.consoleView.LogError("[fgui-automation] " + message);
    } catch (ignored) {
        log(message);
    }
}

function projectBase() {
    try {
        if (!App.project || !App.project.opened) return null;
        return App.project.basePath;
    } catch (ignored) {
        return null;
    }
}

function join(base) {
    let result = base;
    for (let i = 1; i < arguments.length; i++) {
        result = Path.Combine(result, arguments[i]);
    }
    return result;
}

function agentPath(base, name) {
    return join(base, AGENT_FOLDER, name);
}

function readJson(path) {
    if (!FS.Exists(path)) return null;
    return JSON.parse(FS.ReadAllText(path));
}

function writeJson(path, value) {
    const folder = Path.GetDirectoryName(path);
    if (folder && !Directory.Exists(folder)) Directory.CreateDirectory(folder);
    FS.WriteAllText(path, JSON.stringify(value, null, 2));
}

function errorText(exception) {
    if (!exception) return "unknown error";
    return String(exception.message || exception);
}

function writeHeartbeat(base) {
    try {
        const process = CS.System.Diagnostics.Process.GetCurrentProcess();
        writeJson(agentPath(base, HEARTBEAT_FILE), {
            version: VERSION,
            pid: process.Id,
            project: base,
            updatedUtc: new Date().toISOString()
        });
    } catch (exception) {
        warn("写入心跳失败：" + errorText(exception));
    }
}

function packageNames() {
    const result = [];
    const packages = App.project.allPackages;
    for (let i = 0; i < packages.Count; i++) result.push(packages.get_Item(i).name);
    return result;
}

function resolvePackages(requested) {
    const available = packageNames();
    if (!requested || requested.length === 0) return available;
    const result = [];
    for (let i = 0; i < requested.length; i++) {
        const name = String(requested[i]);
        if (available.indexOf(name) < 0) throw new Error("源工程中不存在包：" + name);
        if (result.indexOf(name) < 0) result.push(name);
    }
    return result;
}

function resolvePath(base, value) {
    if (!value) return null;
    return Path.IsPathRooted(value) ? value : Path.GetFullPath(Path.Combine(base, value));
}

function resolvePublishOptions(base, request) {
    const settings = readJson(join(base, "settings", "Publish.json")) || {};
    const codeSettings = settings.codeGeneration || {};
    const output = resolvePath(base, request.outputPath || settings.path);
    if (!output) throw new Error("Publish.json 缺少发布目录，且请求未指定 outputPath。");

    const genCode = request.genCode === undefined || request.genCode === null
        ? !!codeSettings.allowGenCode
        : !!request.genCode;
    const codePath = resolvePath(base, request.codePath || codeSettings.codePath);
    if (genCode && !codePath) throw new Error("已启用代码生成，但 Publish.json 缺少 codeGeneration.codePath。");

    return {
        output: output,
        genCode: genCode,
        codePath: codePath,
        descOnly: !!request.descOnly,
        branch: request.branch || ""
    };
}

function refreshPackages(names, report) {
    if (App.docView && App.docView.HasUnsavedDocuments()) {
        throw new Error("存在未保存的组件文档，已拒绝刷新；请先在编辑器中保存或关闭这些文档。");
    }

    // 关闭文档 -> 包重载 -> 不再自动重开，避免把无人值守的发布流程卡在旧文档上。
    if (App.docView) App.docView.CloseAllDocuments();

    for (let i = 0; i < names.length; i++) {
        const pkg = App.project.GetPackageByName(names[i]);
        if (!pkg) throw new Error("刷新时找不到源包：" + names[i]);
        pkg.Dispose();
        pkg.EnsureOpen();
    }

    report.steps.push({ step: "refresh", packages: names.slice() });
    log("已刷新源包：" + names.join(", "));
}

async function publishOne(name, options) {
    const pkg = App.project.GetPackageByName(name);
    if (!pkg) throw new Error("发布时找不到源包：" + name);

    const handler = new FairyEditor.PublishHandler(pkg, options.branch);
    handler.exportPath = options.output;
    handler.genCode = options.genCode;
    if (options.genCode) handler.exportCodePath = options.codePath;
    handler.publishDescOnly = options.descOnly;

    await puerts.$promise(handler.Run());

    return {
        name: name,
        isSuccess: !!handler.isSuccess,
        useAtlas: !!handler.useAtlas,
        genCode: !!handler.genCode,
        fileName: handler.fileName,
        fileExtension: handler.fileExtension,
        output: handler.exportPath,
        codePath: options.genCode ? options.codePath : null
    };
}

async function processRequest(base, request) {
    const action = request.action || "publish";
    const report = {
        id: request.id || null,
        action: action,
        ok: false,
        version: VERSION,
        startedUtc: new Date().toISOString(),
        finishedUtc: null,
        packages: [],
        steps: [],
        error: null
    };

    try {
        if (["publish", "refresh", "publish-refresh"].indexOf(action) < 0) {
            throw new Error("不支持的 action：" + action);
        }

        const names = resolvePackages(request.packages);
        const refreshBefore = action === "refresh"
            || (action !== "refresh" && request.refreshBefore !== false);

        if (refreshBefore) {
            // 发布前默认重载所有源包，避免只刷新目标包后其他包仍是旧内存状态。
            refreshPackages(action === "refresh" ? names : packageNames(), report);
        }

        if (action !== "refresh") {
            const options = resolvePublishOptions(base, request);
            for (let i = 0; i < names.length; i++) {
                const name = names[i];
                try {
                    const item = await publishOne(name, options);
                    report.packages.push(item);
                    log("发布完成：" + name + " -> " + item.output);
                } catch (exception) {
                    report.packages.push({
                        name: name,
                        isSuccess: false,
                        error: errorText(exception)
                    });
                    error("发布失败：" + name + "：" + errorText(exception));
                }
            }

            const failed = report.packages.filter(function (item) { return !item.isSuccess; });
            if (failed.length > 0) {
                report.error = "部分包发布失败：" + failed.map(function (item) { return item.name; }).join(", ");
            } else {
                report.ok = true;
            }
        } else {
            report.ok = true;
        }
    } catch (exception) {
        report.ok = false;
        report.error = errorText(exception);
        report.stack = String(exception && exception.stack ? exception.stack : "");
        error("自动化请求失败：" + report.error);
    }

    report.finishedUtc = new Date().toISOString();
    try {
        writeJson(agentPath(base, RESULT_FILE), report);
    } catch (exception) {
        error("写入发布结果失败：" + errorText(exception));
    }

    log("请求处理结束：id=" + report.id + "，ok=" + report.ok);
    if (request.quit) {
        try {
            App.Close();
        } catch (exception) {
            error("关闭编辑器失败：" + errorText(exception));
        }
    }
}

function onUpdate() {
    frame++;
    const base = projectBase();
    if (!base) return;

    if (lastHeartbeatFrame < 0 || frame - lastHeartbeatFrame >= HEARTBEAT_INTERVAL) {
        lastHeartbeatFrame = frame;
        writeHeartbeat(base);
    }

    if (busy) return;

    const requestPath = agentPath(base, REQUEST_FILE);
    if (!FS.Exists(requestPath)) return;

    let request;
    try {
        request = readJson(requestPath);
    } catch (exception) {
        warn("请求文件不是有效 JSON，已忽略：" + errorText(exception));
        try { FS.Delete(requestPath); } catch (ignored) { }
        return;
    }

    if (!request) return;
    try { FS.Delete(requestPath); } catch (ignored) { }

    const created = Date.parse(request.createdUtc || "");
    if (request.createdUtc && (!isFinite(created) || Date.now() - created > 10 * 60 * 1000)) {
        warn("请求已过期，已忽略。");
        return;
    }

    busy = true;
    processRequest(base, request)
        .then(function () { busy = false; })
        .catch(function (exception) {
            busy = false;
            error("请求处理异常：" + errorText(exception));
        });
}

log("插件已加载，等待 " + AGENT_FOLDER + "/" + REQUEST_FILE + "。");
try {
    // 编辑器失焦时仍要轮询请求，否则无人值守发布会停在等待状态。
    CS.UnityEngine.Application.runInBackground = true;
} catch (ignored) {
}
App.add_onUpdate(onUpdate);
