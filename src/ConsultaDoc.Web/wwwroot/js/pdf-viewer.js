// Visor mínimo sobre o PDF.js: rolagem contínua, com a camada de texto que recebe o destaque.
// Só as páginas perto da tela são desenhadas. O PdfPanel.razor comanda; cada container tem um visor.
import * as pdfjs from '../lib/pdfjs/pdf.min.mjs';

const lib = new URL('../lib/pdfjs/', import.meta.url);
pdfjs.GlobalWorkerOptions.workerSrc = new URL('pdf.worker.min.mjs', lib).href;

const MAX_PIXEL_RATIO = 2;
const REDRAW_DELAY_MS = 200;
const viewers = new WeakMap();

/** Abre o PDF (ou mantém o que já está aberto) e devolve o número de páginas. */
export async function open(container, url, owner) {
    const current = viewers.get(container);
    if (current?.url === url) {
        await current.ready;
        return current.pages.length;
    }

    close(container);
    const viewer = { container, url, owner, pages: [], highlight: null, currentPage: 0, jumpedTo: null, anchor: null };
    viewers.set(container, viewer);
    viewer.task = pdfjs.getDocument({
        url,
        wasmUrl: new URL('wasm/', lib).href,
        standardFontDataUrl: new URL('standard_fonts/', lib).href,
    });
    viewer.ready = load(viewer);
    try {
        await viewer.ready;
    } catch (error) {
        // Sem isso, tentar de novo devolveria a mesma falha.
        if (viewers.get(container) === viewer)
            close(container);
        throw error;
    }
    return viewer.pages.length;
}

/** Rola até a página e devolve os pedaços de texto dela, na ordem da camada de texto. */
export async function showPage(container, number) {
    const viewer = viewers.get(container);
    const page = viewer.pages[number - 1];
    clearHighlight(viewer);
    viewer.currentPage = number;
    jump(viewer, page.element.offsetTop);
    try {
        return (await textOf(viewer, page)).items.map(item => item.str);
    } catch (error) {
        // O PDF.js guarda a falha da página; só abrindo o PDF de novo dá para tentar outra vez.
        if (viewers.get(container) === viewer)
            close(container);
        throw error;
    }
}

/** Destaca partes do texto de uma página, no lugar do destaque anterior. */
export function highlight(container, number, ranges) {
    const viewer = viewers.get(container);
    clearHighlight(viewer);
    viewer.highlight = { number, ranges, scrolled: false };
    paintHighlight(viewer, viewer.pages[number - 1]);
}

function clearHighlight(viewer) {
    const previous = viewer.highlight;
    viewer.highlight = null;
    if (previous)
        paintHighlight(viewer, viewer.pages[previous.number - 1]);
}

export function close(container) {
    const viewer = viewers.get(container);
    if (!viewer)
        return;
    viewers.delete(container);
    viewer.visibility?.disconnect();
    viewer.resize?.disconnect();
    clearTimeout(viewer.redrawTimer);
    container.removeEventListener('scroll', viewer.onScroll);
    viewer.task.destroy();
    container.replaceChildren();
}

async function load(viewer) {
    const { container } = viewer;
    viewer.pdf = await viewer.task.promise;

    // Até ser desenhada, cada página ocupa o tamanho da primeira.
    const { width, height } = (await viewer.pdf.getPage(1)).getViewport({ scale: 1 });
    for (let number = 1; number <= viewer.pdf.numPages; number++) {
        const element = document.createElement('div');
        element.className = 'pdf-page';
        const page = { number, element };
        viewer.pages.push(page);
        setSize(page, width, height);
        container.append(element);
    }

    rememberPosition(viewer);

    const byElement = new Map(viewer.pages.map(page => [page.element, page]));
    viewer.visibility = new IntersectionObserver(entries => {
        for (const entry of entries) {
            const page = byElement.get(entry.target);
            if (entry.isIntersecting)
                draw(viewer, page);
            else
                erase(page);
        }
    }, { root: container, rootMargin: '100% 0px' });
    viewer.resize = new ResizeObserver(() => {
        viewer.pages.forEach(setScale);
        restorePosition(viewer);
        // O desenho só estica com a página; quando a largura para de mudar, ele é refeito na nitidez certa.
        clearTimeout(viewer.redrawTimer);
        viewer.redrawTimer = setTimeout(() => redrawResized(viewer), REDRAW_DELAY_MS);
    });
    viewer.onScroll = () => {
        rememberPosition(viewer);
        reportPage(viewer);
    };
    viewer.pages.forEach(page => viewer.visibility.observe(page.element));
    viewer.resize.observe(container);
    container.addEventListener('scroll', viewer.onScroll, { passive: true });
}

function setSize(page, width, height) {
    page.width = width;
    page.element.style.aspectRatio = `${width} / ${height}`;
    setScale(page);
}

// A camada de texto do PDF.js usa esta variável para acompanhar a largura da página.
function setScale(page) {
    page.element.style.setProperty('--total-scale-factor', page.element.clientWidth / page.width);
}

function textOf(viewer, page) {
    return page.text ??= viewer.pdf.getPage(page.number).then(pdfPage => pdfPage.getTextContent());
}

async function draw(viewer, page) {
    if (page.drawing)
        return;
    const drawing = page.drawing = {};
    try {
        const pdfPage = await viewer.pdf.getPage(page.number);
        const text = await textOf(viewer, page);
        if (page.drawing !== drawing)
            return;

        const original = pdfPage.getViewport({ scale: 1 });
        setSize(page, original.width, original.height);
        restorePosition(viewer);
        drawing.width = page.element.clientWidth;
        const scale = drawing.width / original.width * Math.min(devicePixelRatio, MAX_PIXEL_RATIO);
        const viewport = pdfPage.getViewport({ scale });

        const canvas = document.createElement('canvas');
        canvas.width = Math.floor(viewport.width);
        canvas.height = Math.floor(viewport.height);
        const layer = document.createElement('div');
        layer.className = 'textLayer';

        drawing.render = pdfPage.render({ canvas, viewport });
        const textLayer = new pdfjs.TextLayer({ textContentSource: text, container: layer, viewport: original });
        await Promise.all([drawing.render.promise, textLayer.render()]);
        if (page.drawing !== drawing)
            return;
        // Só agora, para o desenho anterior ficar na tela enquanto este é feito.
        page.element.replaceChildren(canvas, layer);
        page.spans = textLayer.textDivs;
        paintHighlight(viewer, page);
    } catch (error) {
        // A página saiu da tela, ou o painel fechou, antes de terminar.
        if (page.drawing === drawing && viewers.get(viewer.container) === viewer)
            console.error(`Não foi possível desenhar a página ${page.number}.`, error);
    }
}

function redrawResized(viewer) {
    for (const page of viewer.pages) {
        if (!page.drawing?.width || page.drawing.width === page.element.clientWidth)
            continue;
        page.drawing.render?.cancel();
        page.drawing = null;
        draw(viewer, page);
    }
}

function erase(page) {
    page.drawing?.render?.cancel();
    page.drawing = page.spans = null;
    page.element.replaceChildren();
}

function paintHighlight(viewer, page) {
    if (!page.spans)
        return;

    for (const mark of page.element.querySelectorAll('mark'))
        mark.replaceWith(mark.textContent);

    const wanted = viewer.highlight;
    if (wanted?.number !== page.number)
        return;

    const byItem = Map.groupBy(wanted.ranges, range => range.item);
    for (const [item, ranges] of byItem) {
        const span = page.spans[item];
        const text = span.textContent;
        const parts = [];
        let position = 0;
        for (const { start, end } of ranges) {
            const mark = document.createElement('mark');
            mark.textContent = text.slice(start, end);
            parts.push(text.slice(position, start), mark);
            position = end;
        }
        span.replaceChildren(...parts, text.slice(position));
    }

    // Só na primeira vez: depois, a rolagem é do Visitante.
    const first = page.element.querySelector('mark');
    if (first && !wanted.scrolled) {
        const { container } = viewer;
        const offset = first.getBoundingClientRect().top - container.getBoundingClientRect().top;
        if (offset < 0 || offset > container.clientHeight * 0.7)
            jump(viewer, container.scrollTop + offset - container.clientHeight / 3);
    }
    wanted.scrolled = true;
}

function jump(viewer, top) {
    viewer.container.scrollTop = top;
    viewer.jumpedTo = viewer.container.scrollTop;
    rememberPosition(viewer);
}

// Quando o tamanho das páginas muda (celular girado, página de outro formato), a leitura continua no mesmo ponto.
function rememberPosition(viewer) {
    const top = viewer.container.scrollTop;
    const page = viewer.pages.findLast(p => p.element.offsetTop <= top) ?? viewer.pages[0];
    viewer.anchor = { page, fraction: (top - page.element.offsetTop) / page.element.offsetHeight };
}

function restorePosition(viewer) {
    const { container, anchor: { page, fraction } } = viewer;
    const top = page.element.offsetTop + fraction * page.element.offsetHeight;
    if (Math.abs(container.scrollTop - top) < 1)
        return;
    container.scrollTop = top;
    if (viewer.jumpedTo !== null)
        viewer.jumpedTo = container.scrollTop;
}

function reportPage(viewer) {
    const { container, pages } = viewer;
    // No fim do PDF, a página pedida pode não chegar ao topo: vale a pedida, não a que a rolagem indica.
    if (container.scrollTop === viewer.jumpedTo)
        return;
    viewer.jumpedTo = null;

    const middle = container.scrollTop + container.clientHeight / 2;
    const page = pages.findLast(p => p.element.offsetTop <= middle) ?? pages[0];
    if (page.number !== viewer.currentPage) {
        viewer.currentPage = page.number;
        viewer.owner.invokeMethodAsync('OnPageChanged', page.number);
    }
}
