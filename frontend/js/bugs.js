
const states = ['Ожидает', 'В работе', 'На проверке', 'Закрыт'];
const priorities = ['низкий', 'средний', 'высокий'];

async function loadProjectBugs(
    filter = '',
    list = document.getElementById('project-bug-list'),
    template = document.getElementById('project-bug-template')
)
{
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
                `/api/projects/${projectId}/bugs?offset=${offset}&limit=${limit}${filterQuery}`,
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
                card.dataset.priority = String(bug.priority);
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
            `/api/projects/${projectId}/bugs/${bugId}`,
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
            link.href = `/api/attachments/${encodeURIComponent(attachment.id)}`;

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

        renderBugHistory(bug.history);
        connectBugComments(projectId, bugId, bug);

        if (bug.actions.includes('priority'))
        {
            connectBugPriority(projectId, bugId, bug);
        }

        if (bug.actions.includes('deadline'))
        {
            connectBugDeadline(projectId, bugId, bug);
        }

        if (bug.actions.includes('assign') || bug.actions.includes('reassign'))
        {
            connectBugAssignee(projectId, bugId, bug);
        }
        
        if (bug.actions.includes('take'))
        {
            document.getElementById('bug-take-button').hidden = false;
            connectBugTake(projectId, bugId, bug.version);
        }

        if (bug.actions.includes('submit'))
        {
            document.getElementById('bug-submit-button').hidden = false;
            connectBugSubmit(projectId, bugId, bug.version);
        }


        if (bug.actions.includes('accept'))
        {
            document.getElementById('bug-accept-button').hidden = false;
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

function renderBugHistory(history)
{
    const section = document.getElementById('bug-history');
    const list = document.getElementById('bug-history-list');
    const stateNames = { Waiting: states[0], InWork: states[1], OnReview: states[2], Closed: states[3] };
    const priorityNames = { Low: priorities[0], Medium: priorities[1], High: priorities[2] };
    const dateFormat = new Intl.DateTimeFormat('ru-RU', { day: '2-digit', month: '2-digit' });

    for (const change of history)
    {
        const isReturn = change.property === 0 &&
            change.oldValue === 'OnReview' && change.newValue === 'InWork';
        let action;

        switch (change.property)
        {
            case 0:
                action = change.oldValue
                    ? `Статус изменён на “${stateNames[change.newValue]}”.`
                    : 'создал баг';
                break;
            case 1:
                action = change.assigneeName
                    ? `изменил ответственного. Новый исполнитель — ${change.assigneeName}`
                    : 'изменил ответственного';
                break;
            case 2:
                action = `установил приоритет «${priorityNames[change.newValue]}»`;
                break;
            case 3:
                action = change.newValue
                    ? `установил дедлайн ${change.newValue.split('-').reverse().join('.')}`
                    : 'снял дедлайн';
                break;
            case 4:
                action = 'указал ссылку на релиз';
                break;
            default:
                continue;
        }

        const date = dateFormat.format(new Date(change.createdAt));
        const item = document.createElement('li');
        item.textContent = !change.actorName || (change.property === 0 && change.oldValue)
            ? `${date} — ${action}`
            : `${date} — ${change.actorName} ${action}`;

        if (isReturn && change.reason)
        {
            const details = document.createElement('details');
            const summary = document.createElement('summary');
            const reason = document.createElement('p');

            summary.textContent = 'Причина возврата';
            reason.textContent = change.reason;
            details.append(summary, reason);
            item.append(details);
        }

        list.append(item);
    }

    section.hidden = list.childElementCount === 0;
}

function connectBugAssignee(projectId, bugId, bug)
{
    const action = bug.actions.includes('assign') ? 'assign' : 'reassign';
    const title = action === 'assign' ? 'Назначить ответственного' : 'Сменить ответственного';
    const button = document.getElementById('bug-assignee-button');
    const form = document.getElementById('bug-assignee-form');
    const status = document.getElementById('bug-assignee-status');
    const select = form.elements.memberId;
    const saveButton = form.querySelector('button[type="submit"]');
    const projectUrl = `/api/projects/${projectId}`;

    button.textContent = title;
    document.getElementById('bug-assignee-dialog-title').textContent = title;
    button.hidden = false;

    button.addEventListener('click', async () =>
    {
        button.disabled = true;
        select.replaceChildren(new Option('Выберите разработчика', ''));
        select.disabled = true;
        saveButton.disabled = true;
        status.textContent = 'Загружаем разработчиков…';

        try
        {
            const response = await fetch(`${projectUrl}/members`, { credentials: 'include' });

            if (response.status === 401)
            {
                window.location.replace('index.html');
                return;
            }

            if (!response.ok)
            {
                status.textContent = 'Не удалось загрузить разработчиков';
                return;
            }

            const members = await response.json();
            const developers = members.filter(member =>
                member.isActive && member.roles.includes('Developer') && member.id !== bug.assigneeId);

            for (const member of developers)
            {
                select.add(new Option(`${member.displayName} (${member.login})`, member.id));
            }

            select.disabled = developers.length === 0;
            saveButton.disabled = select.disabled;
            status.textContent = select.disabled ? 'Нет доступных разработчиков' : '';
        }
        catch
        {
            status.textContent = 'Не удалось загрузить разработчиков';
        }
        finally
        {
            button.disabled = false;
        }
    });

    form.addEventListener('submit', async event =>
    {
        event.preventDefault();

        if (saveButton.disabled)
        {
            return;
        }

        const memberId = select.value;

        if (!memberId)
        {
            status.textContent = 'Выберите разработчика из списка';
            return;
        }

        button.disabled = true;
        select.disabled = true;
        saveButton.disabled = true;
        status.textContent = '';

        try
        {
            const response = await fetch(`${projectUrl}/bugs/${bugId}/actions/${action}`,
            {
                method: 'POST',
                headers:
                {
                    'Content-Type': 'application/json',
                    'X-Requested-With': 'BugTracker'
                },
                credentials: 'include',
                body: JSON.stringify({ memberId, version: bug.version })
            });

            if (response.status === 401)
            {
                window.location.replace('index.html');
                return;
            }

            if (!response.ok)
            {
                const problem = await response.json().catch(() => null);
                const messages = Object.values(problem?.errors || {}).flat();

                status.textContent = messages[0] || problem?.detail || 'Не удалось изменить ответственного';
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
            select.disabled = false;
            saveButton.disabled = false;
        }
    });
}

function connectBugPriority(projectId, bugId, bug)
{
    const button = document.getElementById('bug-priority-button');
    const form = document.getElementById('bug-priority-form');
    const status = document.getElementById('bug-priority-status');
    const saveButton = form.querySelector('button[type="submit"]');
    const currentPriority = ['Low', 'Medium', 'High'][bug.priority];

    form.elements.priority.value = currentPriority;
    button.hidden = false;

    form.addEventListener('submit', async event =>
    {
        event.preventDefault();

        if (saveButton.disabled)
        {
            return;
        }

        const priority = form.elements.priority.value;
        const reason = form.elements.reason.value.trim();

        if (!priority || priority === currentPriority)
        {
            status.textContent = 'Выберите другой приоритет';
            return;
        }

        if (!reason)
        {
            status.textContent = 'Укажите основание смены приоритета';
            return;
        }

        saveButton.disabled = true;
        status.textContent = '';

        try
        {
            const response = await fetch(
                `/api/projects/${projectId}/bugs/${bugId}/actions/priority`,
                {
                    method: 'POST',
                    headers:
                    {
                        'Content-Type': 'application/json',
                        'X-Requested-With': 'BugTracker'
                    },
                    credentials: 'include',
                    body: JSON.stringify({ priority, reason, version: bug.version })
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

                status.textContent = messages[0] || problem?.detail || 'Не удалось изменить приоритет';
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

function connectBugDeadline(projectId, bugId, bug)
{
    const button = document.getElementById('bug-deadline-button');
    const form = document.getElementById('bug-deadline-form');
    const status = document.getElementById('bug-deadline-status');
    const saveButton = form.querySelector('button[type="submit"]');
    const currentDeadline = bug.deadline ?? '';

    const today = () => new Intl.DateTimeFormat('sv-SE', { timeZone: 'Asia/Tomsk' }).format(new Date());
    form.elements.deadline.value = currentDeadline;
    form.elements.deadline.min = today();
    button.addEventListener('click', () =>
    {
        form.elements.deadline.min = today();
        status.textContent = '';
    });
    form.elements.deadline.addEventListener('invalid', () =>
    {
        status.textContent = 'Дедлайн не может быть в прошлом';
    });
    button.hidden = false;

    form.addEventListener('submit', async event =>
    {
        event.preventDefault();

        if (saveButton.disabled)
        {
            return;
        }

        const deadline = form.elements.deadline.value;
        const reason = form.elements.reason.value.trim();

        if (!deadline)
        {
            status.textContent = 'Выберите дату дедлайна';
            return;
        }

        if (deadline < today())
        {
            status.textContent = 'Дедлайн не может быть в прошлом';
            return;
        }

        if (deadline === currentDeadline)
        {
            status.textContent = 'Выберите другую дату';
            return;
        }

        if (!reason)
        {
            status.textContent = 'Укажите основание дедлайна';
            return;
        }

        saveButton.disabled = true;
        status.textContent = '';

        try
        {
            const response = await fetch(
                `/api/projects/${projectId}/bugs/${bugId}/actions/deadline`,
                {
                    method: 'POST',
                    headers:
                    {
                        'Content-Type': 'application/json',
                        'X-Requested-With': 'BugTracker'
                    },
                    credentials: 'include',
                    body: JSON.stringify({ deadline, reason, version: bug.version })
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

                status.textContent = messages[0] || problem?.detail || 'Не удалось сохранить дедлайн';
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
                `/api/projects/${projectId}/bugs/${bugId}/actions/take`,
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
                `/api/projects/${projectId}/bugs/${bugId}/actions/submit`,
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
                `/api/projects/${projectId}/bugs/${bugId}/actions/accept`,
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
                `/api/projects/${projectId}/bugs/${bugId}/actions/reject`,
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
    const search = document.getElementById('bug-search');
    const hideClosed = document.getElementById('hide-closed-bugs');

    let cards = [];
    let firstState = null;

    function renderBugOrder()
    {
        if (cards.length === 0)
        {
            return;
        }

        const query = search.value.trim().toLowerCase();
        const visibleCards = cards.filter(card =>
            (!hideClosed.checked || card.dataset.state !== '3') &&
            card.querySelector('h2').textContent.toLowerCase().includes(query));
        const first = visibleCards.filter(card => card.dataset.state === firstState);
        const rest = visibleCards.filter(card => card.dataset.state !== firstState);

        projectBugList.replaceChildren(...first, ...rest);

        if (visibleCards.length === 0)
        {
            projectBugList.textContent = query ? 'По запросу ничего не найдено' : 'После скрытия завершённых багов ничего не осталось';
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

    search.addEventListener('input', renderBugOrder);
    hideClosed.addEventListener('change', renderBugOrder);
    applyBugFilter(null);
}

if (document.getElementById('bug-details'))
{
    loadBugDetails();
}
