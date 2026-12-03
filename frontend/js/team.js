
async function loadProjectTeam()
{
    const teamList = document.getElementById('project-team-list');
    const template = document.getElementById('project-member-template');
    const projectId = new URLSearchParams(window.location.search).get('id');

    if (!projectId)
    {
        teamList.textContent = 'Сначала откройте проект';
        return;
    }

    const roleNames =
    {
        Developer:'разработчик',
        Tester:'тестировщик',
        TeamLead:'тимлид'
    };


    try
    {
        const response = await fetch(`http://127.0.0.1:5134/api/projects/${projectId}/members`,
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
            teamList.textContent = 'Не удалось загрузить команду проекта';
            return;
        }

        const members = await response.json();
        const activeMembers = members.filter(member => member.isActive);

        if (activeMembers.length === 0)
        {
            teamList.textContent = 'В проекте пока нет участников';
            return;
        }

        for (const member of activeMembers)
        {
            const card = template.content.firstElementChild.cloneNode(true);

            card.querySelector('h2').textContent = member.displayName;
            card.querySelector('.person-roles').textContent = member.roles.map(role => roleNames[role] ?? role).join(', ');

            teamList.append(card);
        }
    }
    catch
    {
        teamList.textContent = 'Не удалось связаться с сервером';
    }
}

loadProjectTeam();