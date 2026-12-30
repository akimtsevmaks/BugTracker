async function loadProjects()
{
    const projectList = document.querySelector('.project-list');
    const template = document.getElementById('project-card-template');

    try
    {
        const response =await fetch('/api/projects',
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

        if (projects.length === 0)
        {
            projectList.textContent = 'Проектов пока нет';
            return;
        }

        for (const project of projects)
        {
            const card = template.content.firstElementChild.cloneNode(true);

            card.querySelector('h2').textContent = project.name;
            card.querySelector('p').textContent = project.description;
            const detailsLink = document.createElement('a');
            detailsLink.className = 'button';
            detailsLink.href = `project.html?id=${project.id}`;
            detailsLink.textContent = 'Подробнее';

            card.append(detailsLink);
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
        const response = await fetch('/api/projects',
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



function showProjectActions(project)
{
    document.querySelectorAll('[data-project-admin]').forEach(button =>
    {
        button.hidden = !project.isAdmin;
    });

    document.querySelectorAll('[data-project-role]').forEach(button =>
    {
        button.hidden = !project.roles.includes(button.dataset.projectRole);
    });

    const workloadLink = document.getElementById('project-workload-link');

    if (workloadLink)
    {
        workloadLink.href = `workload.html?id=${project.id}`;
        workloadLink.hidden = !project.roles.includes('TeamLead');
    }

    const createReportLink = document.getElementById('create-report-link');

    if (createReportLink)
    {
        createReportLink.href = `create-report.html?id=${project.id}`;
    }


    const reportsLink = document.getElementById('project-reports-link');

    if (reportsLink)
    {
        reportsLink.href = `reports.html?projectId=${project.id}`;
    }

    const createBugLink = document.getElementById('create-bug-link');

    if (createBugLink)
    {
        createBugLink.href = `create-bug.html?id=${project.id}`;
    }
}


function connectArchiveButton(project)
{
    const archiveButton = document.getElementById('archive-project-button');

    if (!archiveButton || !project.isAdmin)
    {
        return;
    }

    archiveButton.addEventListener('click', async () =>
    {
        if (!window.confirm(`Удалить проект «${project.name}»?`))
        {
            return;
        }

        archiveButton.disabled = true;

        try
        {
            const response = await fetch(`/api/projects/${project.id}`,
            {
                method: 'DELETE',
                headers:
                {
                    'X-Requested-With': 'BugTracker'
                },
                credentials: 'include'
            });

            if (response.status === 401)
            {
                window.location.replace('index.html');
                return;
            }

            if (!response.ok)
            {
                window.alert('Не удалось удалить проект');
                return;
            }

            window.location.replace('projects.html');
        }
        catch
        {
            window.alert('Не удалось связаться с сервером');
        }
        finally
        {
            archiveButton.disabled = false;
        }
    });
}




async function loadProjectDetails(projectId)
{
    try
    {
        const response = await fetch(`/api/projects/${projectId}`,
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
            return;
        }

        const project = await response.json();

        showProjectActions(project);

        connectArchiveButton(project);

        connectProjectEditor(project);
        renderProjectDetails(project);
    }
    catch
    {
        console.error('Не удалось загрузить проект');
    }
}

const selectedProjectId = new URLSearchParams(window.location.search).get('id');

if (selectedProjectId && document.getElementById('project-name'))
{
    loadProjectDetails(selectedProjectId);
}


function renderProjectDetails(project)
{
    document.getElementById('project-team-link').href = `team.html?id=${project.id}`;
    document.getElementById('project-name').textContent = project.name;
    document.getElementById('project-description').textContent = project.description;


    document.getElementById('project-bugs-in-work').textContent = project.counts.inWork;
    document.getElementById('project-bugs-on-review').textContent = project.counts.onReview;
    document.getElementById('project-bugs-closed').textContent = project.counts.closed;
    document.getElementById('project-bugs-waiting').textContent = project.counts.waiting;

    const repositoryLink = document.getElementById('project-repository-link');
    const hasRepositoryLink = /^https?:\/\//i.test(project.repositoryUrl);

    repositoryLink.hidden = !hasRepositoryLink;

    if (hasRepositoryLink)
    {
        repositoryLink.href = project.repositoryUrl;
    }
    else
    {
        repositoryLink.removeAttribute('href');
    }
}




function connectProjectEditor(project)
{
    const form = document.getElementById('edit-project-form');
    const dialog = document.getElementById('project-edit-dialog');

    if (!form || !dialog || !project.isAdmin)
    {
        return;
    }

    const label = document.getElementById('project-edit-label');
    const singleLine = document.getElementById('project-edit-value');
    const description = document.getElementById('project-edit-description');
    let input;
    const error = document.getElementById('project-edit-error');
    const cancelButton = document.getElementById('cancel-project-edit');
    const saveButton = form.querySelector('button[type="submit"]');

    document.querySelectorAll('[data-project-edit]').forEach(button =>
    {
        button.addEventListener('click', () =>
        {
            if (saveButton.disabled)
            {
                return;
            }

            const field = button.dataset.projectEdit;

            form.dataset.field = field;
            singleLine.hidden = field === 'description';
            description.hidden = field !== 'description';
            input = field === 'description' ? description : singleLine;
            form.querySelector('label').htmlFor = input.id;
            label.textContent = button.textContent.trim();
            input.value = project[field] ?? '';
            error.textContent = '';

            dialog.showModal();
            input.focus();
        });
    });

    cancelButton.addEventListener('click', () =>
    {
        dialog.close();
    });

    form.addEventListener('submit', async event =>
    {
        event.preventDefault();

        const field = form.dataset.field;

        if (!field || saveButton.disabled)
        {
            return;
        }

        const value = input.value.trim();

        error.textContent = '';
        saveButton.disabled = true;
        cancelButton.disabled = true;

        try
        {
            const response = await fetch(`/api/projects/${project.id}`,
            {
                method: 'PATCH',
                headers:
                {
                    'Content-Type': 'application/json',
                    'X-Requested-With': 'BugTracker'
                },
                credentials: 'include',
                body: JSON.stringify({ [field]: value })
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

                error.textContent = messages[0] || problem?.detail || 'Не удалось сохранить проект';
                return;
            }

            project[field] = value;
            renderProjectDetails(project);
            dialog.close();
        }
        catch
        {
            error.textContent = 'Не удалось связаться с сервером';
        }
        finally
        {
            saveButton.disabled = false;
            cancelButton.disabled = false;
        }
    });
}




