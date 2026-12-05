
const createReportForm = document.getElementById('create-report-form');
const createReportStatus = document.getElementById('create-report-status');
const cancelReportLink = document.getElementById('cancel-report-link');
const saveReportButton = createReportForm.querySelector('button[type="submit"]');
const reportProjectId = new URLSearchParams(window.location.search).get('id');

if (reportProjectId)
{
    cancelReportLink.href = `project.html?id=${reportProjectId}`;
}
else
{
    createReportStatus.textContent = 'Сначала откройте проект';
    saveReportButton.disabled = true;
}

createReportForm.addEventListener('submit', async event =>
{
    event.preventDefault();

    if (!reportProjectId || saveReportButton.disabled)
    {
        return;
    }

    const content = createReportForm.elements.description.value.trim();
    const reproductionSteps = createReportForm.elements.steps.value.trim();

    if (!content || !reproductionSteps)
    {
        createReportStatus.textContent = 'Введите описание и шаги воспроизведения';
        return;
    }

    createReportStatus.textContent = '';
    saveReportButton.disabled = true;

    try
    {
        const response = await fetch(`http://127.0.0.1:5134/api/projects/${reportProjectId}/reports`,
        {
            method: 'POST',
            headers:
            {
                'Content-Type': 'application/json',
                'X-Requested-With': 'BugTracker'
            },
            credentials: 'include',
            body: JSON.stringify({ content, reproductionSteps })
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

            createReportStatus.textContent = messages[0] || problem?.detail || 'Не удалось создать репорт';
            return;
        }

        createReportForm.reset();
        createReportStatus.textContent = 'Репорт создан';
    }
    catch
    {
        createReportStatus.textContent = 'Не удалось связаться с сервером';
    }
    finally
    {
        saveReportButton.disabled = false;
    }
});