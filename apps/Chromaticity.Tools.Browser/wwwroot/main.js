import { getLanguage, getToolName, onLanguageChange } from './language.js';
import { createStartupProgress } from './startup.js';

const links = [...document.querySelectorAll('.tools-nav a[data-tool]')];
const navigation = new AbortController();
let program;
let activeLink;

function selectTool(link) {
    const tool = link.dataset.tool;
    if (program && !program.ShowTool(tool)) return false;
    activeLink?.removeAttribute('aria-current');
    activeLink = link;
    link.setAttribute('aria-current', 'page');
    document.body.dataset.tool = tool;
    document.title = `${getToolName(tool)} · ChromaticityDotNet`;
    return true;
}

function navigate(event) {
    const link = event.currentTarget;
    // Keep normal browser behaviour for opening another tab or window.
    if (event.defaultPrevented || event.button !== 0 || event.metaKey || event.ctrlKey ||
        event.shiftKey || event.altKey || link.origin !== location.origin) return;
    if (link !== activeLink) {
        if (!selectTool(link)) return;
        history.pushState(null, '', link.href);
    }
    event.preventDefault();
}

for (const link of links) {
    // Pages serves clean URLs. Local static servers need the physical .html paths.
    if (!location.pathname.endsWith('.html')) link.pathname = link.pathname.replace(/\.html$/, '');
    link.addEventListener('click', navigate, { signal: navigation.signal });
}
selectTool(links.find(link => link.dataset.tool === document.body.dataset.tool) ?? links[0]);
window.addEventListener('popstate', () => {
    const link = links.find(link => link.pathname === location.pathname);
    if (link && link !== activeLink && !selectTool(link)) location.reload();
}, { signal: navigation.signal });

const startup = createStartupProgress();
try {
    // Fetch through the SDK import map, but let Avalonia evaluate the module
    // only once the .NET runtime is available.
    if (import.meta.resolve) {
        const preload = document.createElement('link');
        preload.rel = 'modulepreload';
        preload.href = import.meta.resolve('./_content/Avalonia.Browser/avalonia.js');
        document.head.append(preload);
    }
    const { dotnet } = await import('./_framework/dotnet.js');
    const runtime = await dotnet.withDiagnosticTracing(false)
        .withOnConfigLoaded(config => startup.configLoaded(config))
        .withResourceLoader((type, name, uri) => { startup.resourceRequested(name, uri); })
        .withModuleConfig({ onDownloadResourceProgress: (loaded, total) => startup.resourcesLoaded(loaded, total) })
        .create();
    startup.setPhase('starting');
    runtime.setModuleImports('chromaticity-files', {
        downloadCsv(fileName, text) {
            const blob = new Blob(['\uFEFF', text], { type: 'text/csv;charset=utf-8' });
            const url = URL.createObjectURL(blob);
            const link = document.createElement('a');
            link.href = url;
            link.download = fileName;
            document.body.appendChild(link);
            link.click();
            link.remove();
            setTimeout(() => URL.revokeObjectURL(url), 60000);
        }
    });
    const assembly = runtime.getConfig().mainAssemblyName;
    const exports = await runtime.getAssemblyExports(assembly);
    // Users can change tools during the initial download or while runMain starts.
    const tool = activeLink.dataset.tool;
    await runtime.runMain(assembly, [tool, getLanguage()]);
    program = exports.Program;
    if (tool !== activeLink.dataset.tool) program.ShowTool(activeLink.dataset.tool);
    program.SetLanguage(getLanguage());
    onLanguageChange(value => program.SetLanguage(value));
    startup.complete();
} catch (error) {
    navigation.abort();
    console.error('Chromaticity startup failed', error);
    startup.fail(error);
}
