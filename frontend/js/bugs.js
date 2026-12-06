
const states = ['Ожидает', 'В работе', 'На проверке', 'Закрыт'];
const priorities = ['низкий', 'средний', 'высокий'];

async function loadProjectBugs(filter = '')
{
    const list = document.getElementById('project-bug-list');
    const template = document.getElementById('project-bug-template');
    const projectId = new URLSearchParams(window.location.search).get('id');

    if (!projectId)
    {
        list.textContent = 'Сначала откройте проект';
        return;
    }


    const limit = 100;
    const filterQuery = filter ? `&${filter}` : '';

    list.replaceChildren();

    try
    {
        for (let offset = 0; ; offset += limit)
        {
            const response = await fetch(
                `http://127.0.0.1:5134/api/projects/${projectId}/bugs?offset=${offset}&limit=${limit}${filterQuery}`,
                { credentials: 'include' }
            );

            if (response.status === 401)
            {
                window.location.replace('index.html');
                return;
            }

            if (!response.ok)
            {
                list.textContent = 'Не удалось загрузить список багов';
                return;
            }

            const bugs = await response.json();

            for (const bug of bugs)
            {
                const card = template.content.firstElementChild.cloneNode(true);
                card.dataset.state = String(bug.state);
                card.querySelector('h2').textContent = bug.title;
                card.querySelector('.bug-state').textContent = states[bug.state];
                card.querySelector('.priority').textContent = `Приоритет бага: ${priorities[bug.priority]}`;

                list.append(card);
                card.querySelector('a').href = `bug.html?projectId=${projectId}&id=${bug.id}`;
            }

            if (bugs.length < limit)
            {
                break;
            }
        }

        if (list.childElementCount === 0)
        {
            list.textContent = filter ? 'По этому фильтру багов нет' : 'В проекте пока нет багов';
        }
    }
    catch
    {
        list.textContent = 'Не удалось загрузить список багов';
    }
}

async function loadBugDetails()
{
    const details = document.getElementById('bug-details');
    const status = document.getElementById('bug-details-status');
    const params = new URLSearchParams(window.location.search);
    const projectId = params.get('projectId');
    const bugId = params.get('id');

    if (!projectId || !bugId)
    {
        status.textContent = 'Откройте баг из списка проекта';
        return;
    }

    try
    {
        const response = await fetch(
            `http://127.0.0.1:5134/api/projects/${projectId}/bugs/${bugId}`,
            { credentials: 'include' }
        );

        if (response.status === 401)
        {
            window.location.replace('index.html');
            return;
        }

        if (response.status === 404)
        {
            status.textContent = 'Баг не найден или недоступен';
            return;
        }

        if (!response.ok)
        {
            status.textContent = 'Не удалось загрузить баг';
            return;
        }

        const bug = await response.json();

        document.getElementById('bug-title').textContent = bug.title;

        const bugState = document.getElementById('bug-state');
        bugState.textContent = states[bug.state];
        bugState.dataset.state = bug.state;

        document.getElementById('bug-priority').textContent = priorities[bug.priority];
        const priorityChange = bug.history.findLast(change => change.property === 2);

        if (priorityChange?.reason)
        {
            const reason = document.getElementById('bug-priority-reason');
            reason.textContent = `Основание: ${priorityChange.reason}`;
            reason.hidden = false;
        }

        document.getElementById('bug-description').textContent = bug.description;
        document.getElementById('bug-assignee').textContent = bug.assigneeName || 'Не назначен';
        document.getElementById('bug-steps').textContent = bug.reproductionSteps;
        document.getElementById('bug-deadline').textContent =
            bug.deadline ? bug.deadline.split('-').reverse().join('.') : '—';

        if (bug.sourceReportId)
        {
            document.getElementById('bug-report-link').href =
                `report.html?projectId=${projectId}&id=${bug.sourceReportId}`;

            document.getElementById('bug-report').hidden = false;
        }

        const attachmentList = document.getElementById('bug-attachment-list');

        for (const attachment of bug.attachments)
        {
            const link = document.createElement('a');
            link.className = 'attachment-button';
            link.href = `http://127.0.0.1:5134/api/attachments/${encodeURIComponent(attachment.id)}`;

            const icon = document.createElement('img');
            icon.src = '../assets/file.svg';
            icon.alt = '';

            link.append(icon, attachment.fileName);
            attachmentList.append(link);
        }

        document.getElementById('bug-attachments').hidden = bug.attachments.length === 0;
        
        const priorityReason = bug.history.findLast(change => change.property === 2)?.reason;
        const deadlineReason = bug.history.findLast(change => change.property === 3)?.reason;

        if (priorityReason)
        {
            const reason = document.getElementById('bug-priority-reason');
            reason.textContent = `Основание: ${priorityReason}`;
            reason.hidden = false;
        }

        if (deadlineReason)
        {
            const reason = document.getElementById('bug-deadline-reason');
            reason.textContent = `Основание: ${deadlineReason}`;
            reason.hidden = false;
        }

        if (/^https?:\/\//i.test(bug.releaseUrl))
        {
            const releaseLink = document.getElementById('bug-release-link');
            releaseLink.href = bug.releaseUrl;
            releaseLink.hidden = false;
        }

        const commitList = document.getElementById('bug-commit-links');
        const links = bug.attempts.flatMap(attempt => attempt.links);

        for (const url of new Set(links))
        {
            if (!/^https?:\/\//i.test(url))
            {
                continue;
            }

            const item = document.createElement('li');
            const link = document.createElement('a');

            link.href = url;
            link.textContent = url;
            item.append(link);
            commitList.append(item);
        }

        document.getElementById('bug-commits-button').hidden = commitList.childElementCount === 0;

        if (bug.actions.includes('take'))
        {
            document.getElementById('bug-take-actions').hidden = false;
            connectBugTake(projectId, bugId, bug.version);
        }

        if (bug.actions.includes('submit'))
        {
            document.getElementById('bug-submit-actions').hidden = false;
            connectBugSubmit(projectId, bugId, bug.version);
        }


        if (bug.actions.includes('accept'))
        {
            document.getElementById('bug-accept-actions').hidden = false;
            connectBugAccept(projectId, bugId, bug.version);
        }

        if (bug.actions.includes('reject'))
        {
            document.getElementById('bug-reject-form').hidden = false;
            connectBugReject(projectId, bugId, bug.version);
        }

        status.hidden = true;
        details.hidden = false;
    }
    catch
    {
        status.textContent = 'Не удалось загрузить баг';
    }
}

function connectBugTake(projectId, bugId, version)
{
    const button = document.getElementById('bug-take-button');
    const status = document.getElementById('bug-take-status');

    button.addEventListener('click', async () =>
    {
        button.disabled = true;
        status.textContent = '';

        try
        {
            const response = await fetch(
                `http://127.0.0.1:5134/api/projects/${projectId}/bugs/${bugId}/actions/take`,
                {
                    method: 'POST',
                    headers:
                    {
                        'Content-Type': 'application/json',
                        'X-Requested-With': 'BugTracker'
                    },
                    credentials: 'include',
                    body: JSON.stringify({ version })
                }
            );

            if (response.status === 401)
            {
                window.location.replace('index.html');
                return;
            }

            if (!response.ok)
            {
                const problem = await response.json().catch(() => null);
                status.textContent = problem?.detail || 'Не удалось взять баг в работу';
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
            button.disabled = false;
        }
    });
}


function connectBugSubmit(projectId, bugId, version)
{
    const form = document.getElementById('bug-submit-form');
    const status = document.getElementById('bug-submit-status');
    const button = form.querySelector('button[type="submit"]');

    form.addEventListener('submit', async event =>
    {
        event.preventDefault();

        if (button.disabled)
        {
            return;
        }

        const links = form.elements.links.value.split('\n').map(link => link.trim()).filter(Boolean);

        if (links.length === 0 || links.length > 20)
        {
            status.textContent = 'Добавьте от 1 до 20 ссылок';
            return;
        }

        if (links.some(link => !/^https?:\/\/\S+$/i.test(link)))
        {
            status.textContent = 'Введите полные ссылки, по одной на строку';
            return;
        }

        button.disabled = true;
        status.textContent = '';

        try
        {
            const response = await fetch(
                `http://127.0.0.1:5134/api/projects/${projectId}/bugs/${bugId}/actions/submit`,
                {
                    method: 'POST',
                    headers:
                    {
                        'Content-Type': 'application/json',
                        'X-Requested-With': 'BugTracker'
                    },
                    credentials: 'include',
                    body: JSON.stringify({ links, version })
                }
            );

            if (response.status === 401)
            {
                window.location.replace('index.html');
                return;
            }

            if (!response.ok)
            {
                const problem = await response.json().catch(() => null);
                const messages = Object.values(problem?.errors || {}).flat();

                status.textContent = messages[0] || problem?.detail || 'Не удалось отправить баг на проверку';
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
            button.disabled = false;
        }
    });
}



function connectBugAccept(projectId, bugId, version)
{
    const form = document.getElementById('bug-accept-form');
    const status = document.getElementById('bug-accept-status');
    const saveButton = form.querySelector('button[type="submit"]');

    form.addEventListener('submit', async event =>
    {
        event.preventDefault();

        if (saveButton.disabled)
        {
            return;
        }

        const releaseUrl = form.elements.releaseUrl.value.trim();

        if (!/^https?:\/\/\S+$/i.test(releaseUrl))
        {
            status.textContent = 'Вставьте полную ссылку на релиз';
            return;
        }

        saveButton.disabled = true;
        status.textContent = '';

        try
        {
            const response = await fetch(
                `http://127.0.0.1:5134/api/projects/${projectId}/bugs/${bugId}/actions/accept`,
                {
                    method: 'POST',
                    headers:
                    {
                        'Content-Type': 'application/json',
                        'X-Requested-With': 'BugTracker'
                    },
                    credentials: 'include',
                    body: JSON.stringify({ releaseUrl, version })
                }
            );

            if (response.status === 401)
            {
                window.location.replace('index.html');
                return;
            }

            if (!response.ok)
            {
                const problem = await response.json().catch(() => null);
                const messages = Object.values(problem?.errors || {}).flat();

                status.textContent = messages[0] || problem?.detail || 'Не удалось закрыть баг';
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
            saveButton.disabled = false;
        }
    });
}

function connectBugReject(projectId, bugId, version)
{
    const form = document.getElementById('bug-reject-form');
    const status = document.getElementById('bug-reject-status');
    const button = form.querySelector('button[type="submit"]');

    form.addEventListener('submit', async event =>
    {
        event.preventDefault();

        if (button.disabled)
        {
            return;
        }

        const reason = form.elements.reason.value.trim();

        if (!reason)
        {
            status.textContent = 'Напишите причину возврата';
            return;
        }

        button.disabled = true;
        status.textContent = '';

        try
        {
            const response = await fetch(
                `http://127.0.0.1:5134/api/projects/${projectId}/bugs/${bugId}/actions/reject`,
                {
                    method: 'POST',
                    headers:
                    {
                        'Content-Type': 'application/json',
                        'X-Requested-With': 'BugTracker'
                    },
                    credentials: 'include',
                    body: JSON.stringify({ reason, version })
                }
            );

            if (response.status === 401)
            {
                window.location.replace('index.html');
                return;
            }

            if (!response.ok)
            {
                const problem = await response.json().catch(() => null);
                const messages = Object.values(problem?.errors || {}).flat();

                status.textContent = messages[0] || problem?.detail || `Не удалось вернуть баг (${response.status})`;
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
            button.disabled = false;
        }
    });
}


const projectBugList = document.getElementById('project-bug-list');

if (projectBugList)
{
    const filterButtons = document.querySelectorAll('[data-bug-filter]');
    const sortButtons = document.querySelectorAll('[data-bug-sort]');
    const hideClosed = document.getElementById('hide-closed-bugs');

    let cards = [];
    let firstState = null;

    function renderBugOrder()
    {
        if (cards.length === 0)
        {
            return;
        }

        const visibleCards = cards.filter(card => !hideClosed.checked || card.dataset.state !== '3');
        const first = visibleCards.filter(card => card.dataset.state === firstState);
        const rest = visibleCards.filter(card => card.dataset.state !== firstState);

        projectBugList.replaceChildren(...first, ...rest);

        if (visibleCards.length === 0)
        {
            projectBugList.textContent = 'После скрытия завершённых багов ничего не осталось';
        }
    }

    async function applyBugFilter(activeButton)
    {
        filterButtons.forEach(button =>
        {
            button.setAttribute('aria-pressed', String(button === activeButton));
            button.disabled = true;
        });

        try
        {
            cards = [];
            await loadProjectBugs(activeButton?.dataset.bugFilter || '');
            cards = Array.from(projectBugList.querySelectorAll('.bug-card'));
            renderBugOrder();
        }
        finally
        {
            filterButtons.forEach(button =>
            {
                button.disabled = false;
            });
        }
    }

    filterButtons.forEach(button =>
    {
        button.addEventListener('click', () =>
        {
            const isActive = button.getAttribute('aria-pressed') === 'true';
            return applyBugFilter(isActive ? null : button);
        });
    });

    sortButtons.forEach(button =>
    {
        button.addEventListener('click', () =>
        {
            const selectedState = button.dataset.bugSort;
            firstState = firstState === selectedState ? null : selectedState;

            sortButtons.forEach(sortButton =>
            {
                sortButton.setAttribute('aria-pressed', String(sortButton.dataset.bugSort === firstState));
            });

            renderBugOrder();
        });
    });

    hideClosed.addEventListener('change', renderBugOrder);
    applyBugFilter(null);
}

if (document.getElementById('bug-details'))
{
    loadBugDetails();
}