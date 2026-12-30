
const reportStateNames = ['Не обработан', 'В обработке', 'Обработан'];

async function readReportData(url, message)
{
    const response = await fetch(url, { credentials: 'include' });

    if (response.status === 401)
    {
        window.location.replace('index.html');
    }

    if (!response.ok)
    {
        throw new Error(message);
    }

    return response.json();
}

async function loadReports()
{
    const list = document.getElementById('report-list');
    const details = document.getElementById('report-details');
    const status = document.getElementById('report-view-status');
    const parameters = new URLSearchParams(window.location.search);
    const projectId = parameters.get('projectId');
    const reportId = parameters.get('id');

    if (!projectId || (details && !reportId))
    {
        (list || status).textContent = 'Откройте репорты из проекта';
        return;
    }

    const url = `/api/projects/${encodeURIComponent(projectId)}/reports`;

    try
    {
        if (details)
        {
            const reportUrl = `${url}/${encodeURIComponent(reportId)}`;
            const report = await readReportData(reportUrl, 'Не удалось открыть репорт');

            const description = report.content;
            document.getElementById('report-title').textContent = description.length > 60 ? `${description.slice(0, 60)}…` : description;
            const state = document.getElementById('report-state');
            state.textContent = reportStateNames[report.state] ?? 'Неизвестный статус';
            state.classList.toggle('status-in-progress', report.state === 1);
            state.classList.toggle('status-processed', report.state === 2);

            document.getElementById('report-source').textContent = report.source;
            document.getElementById('report-content').textContent = report.content;
            document.getElementById('report-handler').textContent = report.handlerName ?? '—';
            document.getElementById('report-steps').textContent = report.reproductionSteps ?? '—';
            document.getElementById('report-explanation').textContent = report.explanation || 'Комментарий отсутствует';

            if (report.bugId)
            {
                const bugLink = document.getElementById('report-created-bug');
                bugLink.href = `bug.html?projectId=${projectId}&id=${report.bugId}`;
                bugLink.hidden = false;
            }

            const attachmentList = document.getElementById('report-attachment-list');

            for (const attachment of report.attachments)
            {
                const link = document.createElement('a');
                link.className = 'attachment-button';
                link.href = `/api/attachments/${encodeURIComponent(attachment.id)}`;

                const icon = document.createElement('img');
                icon.src = '../assets/file.svg';
                icon.alt = '';

                link.append(icon, attachment.fileName);
                attachmentList.append(link);
            }

            document.getElementById('report-attachments').hidden = report.attachments.length === 0;

            const takeButton = document.getElementById('take-report-button');
            const createBugLink = document.getElementById('create-bug-from-report-link');
            const completeButton = document.getElementById('complete-report-button');
            const completeForm = document.getElementById('complete-report-form');
            const completeError = document.getElementById('complete-report-error');
            const completeButtons = [...completeForm.querySelectorAll('button[type="submit"]')];

            takeButton.hidden = !report.actions.includes('take');
            takeButton.addEventListener('click', () =>
            {
                sendReportAction(
                    reportUrl,
                    'take',
                    { version: report.version },
                    [takeButton],
                    status,
                    'Не удалось взять репорт в обработку'
                );
            });

            createBugLink.href = `create-bug.html?id=${encodeURIComponent(projectId)}&reportId=${encodeURIComponent(reportId)}`;
            createBugLink.hidden = !report.actions.includes('createBug');

            completeButton.hidden = !report.actions.includes('complete');
            completeButton.addEventListener('click', () => { completeError.textContent = ''; });
            completeForm.addEventListener('submit', event =>
            {
                event.preventDefault();

                const explanation = event.submitter?.value === 'without-comment'
                    ? null
                    : completeForm.elements.comment.value.trim() || null;

                if (!explanation && event.submitter?.value !== 'without-comment')
                {
                    completeError.textContent = 'Введите комментарий. Чтобы завершить без комментария, нажмите крестик.';
                    completeForm.elements.comment.focus();
                    return;
                }

                sendReportAction(
                    reportUrl,
                    'complete',
                    { explanation, version: report.version },
                    completeButtons,
                    completeError,
                    'Не удалось завершить обработку'
                );
            });

            details.hidden = false;
            return;
        }

        const template = document.getElementById('report-card-template');
        const limit = 100;
        const states = 'states=NotProcessed&states=InProcessing&states=Processed';

        for (let offset = 0; ; offset += limit)
        {
            const reports = await readReportData(
                `${url}?${states}&offset=${offset}&limit=${limit}`,
                'Не удалось загрузить список репортов'
            );

            for (const report of reports)
            {
                const card = template.content.firstElementChild.cloneNode(true);
                card.dataset.state = String(report.state);
                const description = report.content;
                const state = card.querySelector('.report-status');

                card.querySelector('h2').textContent = description.length > 60 ? `${description.slice(0, 60)}…` : description;
                state.textContent = reportStateNames[report.state] ?? 'Неизвестный статус';
                state.classList.toggle('status-in-progress', report.state === 1);
                state.classList.toggle('status-processed', report.state === 2);
                card.querySelector('.report-source').textContent = report.source;
                card.querySelector('a').href = `report.html?projectId=${encodeURIComponent(projectId)}&id=${encodeURIComponent(report.id)}`;

                list.append(card);
            }

            if (reports.length < limit)
            {
                break;
            }
        }

        if (list.childElementCount === 0)
        {
            list.textContent = 'В проекте пока нет репортов';
            return;
        }

        const filter = document.getElementById('report-filter');
        const cards = Array.from(list.children);
        filter.disabled = false;
        filter.addEventListener('change', () =>
        {
            const visible = cards.filter(card => !filter.value || card.dataset.state === filter.value);
            list.replaceChildren(...visible);
            if (!visible.length) list.textContent = 'Репортов с таким статусом нет';
        });
    }
    catch (error)
    {
        (list || status).textContent = error instanceof TypeError
            ? 'Не удалось связаться с сервером'
            : error.message;
    }
}


async function sendReportAction(url, action, body, buttons, status, failureMessage)
{
    if (buttons[0].disabled)
    {
        return;
    }

    buttons.forEach(button =>
    {
        button.disabled = true;
    });

    status.textContent = '';

    try
    {
        const response = await fetch(`${url}/actions/${action}`,
        {
            method: 'POST',
            headers:
            {
                'Content-Type': 'application/json',
                'X-Requested-With': 'BugTracker'
            },
            credentials: 'include',
            body: JSON.stringify(body)
        });

        if (response.status === 401)
        {
            window.location.replace('index.html');
            return;
        }

        if (!response.ok)
        {
            const problem = await response.json().catch(() => null);
            const errors = Object.values(problem?.errors || {}).flat();

            status.textContent = errors[0] || problem?.detail || failureMessage;
            return;
        }

        window.location.reload();
    }
    catch
    {
        status.textContent = 'Не удалось связаться с сервером';
    }
    finally
    {
        buttons.forEach(button =>
        {
            button.disabled = false;
        });
    }
}

loadReports();