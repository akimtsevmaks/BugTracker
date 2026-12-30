

const createBugForm = document.getElementById('create-bug-form');
const createBugStatus = document.getElementById('create-bug-status');
const saveBugButton = createBugForm.querySelector('button[type="submit"]');
const priorityForm = document.getElementById('bug-priority-form');
const priorityButton = document.getElementById('bug-priority-button');
const cancelBugLink = document.getElementById('cancel-bug-link');

const parameters = new URLSearchParams(window.location.search);
const projectId = parameters.get('id');
const sourceReportId = parameters.get('reportId') || null;
const projectUrl = `/api/projects/${projectId}`;


const bugFiles = createBugForm.elements.files;
const selectedBugFiles = document.getElementById('selected-bug-files');

document.getElementById('attach-bug-files').addEventListener('click', () =>
{
    bugFiles.click();
});

bugFiles.addEventListener('change', () =>
{
    selectedBugFiles.textContent = Array.from(bugFiles.files, file => file.name).join(', ');
});

let priority = '';

priorityForm.addEventListener('submit', event =>
{
    event.preventDefault();

    const selected = priorityForm.querySelector('input[name="priority"]:checked');

    if (!selected)
    {
        return;
    }

    priority = selected.value;
    priorityButton.textContent = selected.closest('label').querySelector('span').textContent.trim();
    priorityForm.closest('dialog').close();
});

async function prepareBugForm()
{
    const access = document.getElementById('bug-access-status');
    if (!projectId)
    {
        access.textContent = 'Сначала откройте проект';
        return;
    }

    try
    {
        const response = await fetch(projectUrl);

        if (response.status === 401)
        {
            window.location.replace('index.html');
            return;
        }

        if (!response.ok)
        {
            access.textContent = 'Не удалось проверить доступ к проекту';
            return;
        }

        const project = await response.json();

        if (!project.roles.includes('Tester'))
        {
            access.textContent = 'Создавать баги может только тестировщик проекта';
            return;
        }
    }
    catch
    {
        access.textContent = 'Не удалось проверить доступ к проекту';
        return;
    }

    access.hidden = true;
    createBugForm.hidden = false;
    cancelBugLink.href = sourceReportId
        ? `report.html?projectId=${projectId}&id=${sourceReportId}`
        : `project.html?id=${projectId}`;

    if (!sourceReportId)
    {
        saveBugButton.disabled = false;
        return;
    }


    createBugForm.elements.reportLink.value = cancelBugLink.href;
    createBugForm.elements.reportLink.readOnly = true;

    try
    {
        const response = await fetch(`${projectUrl}/reports/${sourceReportId}`,
        {
            credentials: 'include'
        });

        if (response.status === 401)
        {
            window.location.replace('index.html');
            return;
        }

        if (!response.ok)
        {
            createBugStatus.textContent = 'Не удалось открыть исходный репорт';
            return;
        }

        const report = await response.json();

        if (!report.actions.includes('createBug'))
        {
            createBugStatus.textContent = 'Создание бага по этому репорту сейчас недоступно';
            return;
        }

        createBugForm.elements.description.value = report.content;
        createBugForm.elements.steps.value = report.reproductionSteps ?? '';
        saveBugButton.disabled = false;
    }
    catch
    {
        createBugStatus.textContent = 'Не удалось загрузить исходный репорт';
    }
}

createBugForm.addEventListener('submit', async event =>
{
    event.preventDefault();

    if (saveBugButton.disabled)
    {
        return;
    }

    const title = createBugForm.elements.title.value.trim();
    const description = createBugForm.elements.description.value.trim();
    const reproductionSteps = createBugForm.elements.steps.value.trim();
    const priorityReason = createBugForm.elements.priorityReason.value.trim();

    if (!title || !description || !reproductionSteps || !priority)
    {
        createBugStatus.textContent = 'Заполните название, описание, шаги и выберите приоритет';
        return;
    }

    let linkedReportId = sourceReportId;
    const reportLink = createBugForm.elements.reportLink.value.trim();

    if (!linkedReportId && reportLink)
    {
        try
        {
            const link = new URL(reportLink, window.location.href);
            const reportPage = new URL('report.html', window.location.href);
            const id = link.searchParams.get('id');

            if (link.origin === reportPage.origin &&
                link.pathname === reportPage.pathname &&
                link.searchParams.get('projectId') === projectId &&
                /^[\da-f]{8}(?:-[\da-f]{4}){3}-[\da-f]{12}$/i.test(id))
            {
                linkedReportId = id;
            }
        }
        catch
        {
            linkedReportId = null;
        }

        if (!linkedReportId)
        {
            createBugStatus.textContent = 'Вставьте ссылку на репорт из этого проекта';
            return;
        }
    }

    saveBugButton.disabled = true;
    createBugStatus.textContent = '';

    try
    {
        const formData = new FormData();
        formData.append('data', JSON.stringify(
        {
            title,
            description,
            reproductionSteps,
            priority,
            sourceReportId: linkedReportId,
            priorityReason
        }));

        for (const file of bugFiles.files)
        {
            formData.append('files', file);
        }

        const response = await fetch(`${projectUrl}/bugs`,
        {
            method: 'POST',
            headers:
            {
                'X-Requested-With': 'BugTracker'
            },
            credentials: 'include',
            body: formData
        });

        if (response.status === 401)
        {
            window.location.replace('index.html');
            return;
        }

        if (response.status === 413)
        {
            createBugStatus.textContent = 'Размер запроса превышает 16 МиБ';
            return;
        }

        if (!response.ok)
        {
            const problem = await response.json().catch(() => null);
            const messages = Object.values(problem?.errors || {}).flat();

            createBugStatus.textContent = messages[0] || problem?.detail || 'Не удалось создать баг';
            return;
        }

        window.location.assign(cancelBugLink.href);
    }
    catch
    {
        createBugStatus.textContent = 'Не удалось связаться с сервером';
    }
    finally
    {
        saveBugButton.disabled = false;
    }
});

prepareBugForm();
