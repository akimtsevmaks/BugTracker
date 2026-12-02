async function loadProjects()
{
    const projectList = document.querySelector('.project-list');
    const template = document.getElementById('project-card-template');

    try
    {
        const response =await fetch('http://127.0.0.1:5134/api/projects',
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
            projectList.textContent = 'Не удалось загрузить проекты';
            return;
        }

        const projects = await response.json();

        for (const project of projects)
        {
            const card = template.content.firstElementChild.cloneNode(true);

            card.querySelector('h2').textContent = project.name;
            card.querySelector('p').textContent = project.description;

            projectList.append(card);
        }
    }
    catch
    {
        projectList.textContent = 'Не удалось связаться с сервером';
    }
}

if (document.querySelector('.project-list'))
{
    loadProjects();
}

const createProjectForm = document.getElementById('create-project-form');

createProjectForm?.addEventListener('submit', async event =>
{
    event.preventDefault();

    const name = createProjectForm.elements.name.value.trim();
    const description = createProjectForm.elements.description.value.trim();
    const repositoryUrl = createProjectForm.elements.repository.value.trim();
    const status = document.getElementById('create-project-status');

    if (!name || !description)
    {
        status.textContent = 'Введите название и описание проекта';
        return;
    }

    const saveButton = createProjectForm.querySelector('button[type="submit"]');
    status.textContent = '';
    saveButton.disabled = true;

    try
    {
        const response = await fetch('http://127.0.0.1:5134/api/projects',
        {
            method: 'POST',
            headers:
            {
                'Content-Type': 'application/json',
                'X-Requested-With': 'BugTracker'
            },
            credentials: 'include',
            body: JSON.stringify({ name, description, repositoryUrl })
        });

        if (response.status === 401)
        {
            window.location.replace('index.html');
            return;
        }

        if (!response.ok)
        {
            const error = await response.json().catch(() => null);
            const messages = Object.values(error?.errors || {}).flat();
            status.textContent = messages[0] || error?.detail || 'Не удалось создать проект';
            return;
        }

        window.location.assign(createProjectForm.action);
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