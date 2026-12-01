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

loadProjects();