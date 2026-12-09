
async function loadAvailableUsers()
{
    const list = document.getElementById('available-users-list');
    const template = document.getElementById('available-user-template');
    const projectId = new URLSearchParams(window.location.search).get('id');

    if (!projectId)
    {
        list.textContent = 'Сначала откройте проект';
        return;
    }

    const form = document.getElementById('add-project-member-form');
    const error = document.getElementById('add-project-member-error');
    const dialog = form.closest('dialog');
    const saveButton = form.querySelector('button[type="submit"]');

    form.addEventListener('submit', event =>
    {
        event.preventDefault();
        addProjectMember(projectId, form, error, saveButton);
    });

    try
    {
        const [usersResponse, membersResponse] = await Promise.all([
            fetch('http://127.0.0.1:5134/api/users', { credentials: 'include'}),
            fetch(`http://127.0.0.1:5134/api/projects/${projectId}/members`,
            {
                credentials: 'include'
            })
        ]);

        if (usersResponse.status === 401 || membersResponse.status === 401)
        {
            window.location.replace('index.html');
            return;
        }

        if (!usersResponse.ok || !membersResponse.ok)
        {
            list.textContent = 'Не удалось загрузить список пользователей';
            return;
        }

        const users = await usersResponse.json();
        const members = await membersResponse.json();

        const availableUsers = users.filter(user =>
        {
            return user.isActive !== false &&
                !members.some(member => member.isActive && member.userId === user.id);
        });

        if (availableUsers.length === 0)
        {
            list.textContent = 'Нет пользователей, которых можно добавить';
            return;
        }

        for (const user of availableUsers)
        {
            const card = template.content.firstElementChild.cloneNode(true);
            card.querySelector('h2').textContent = user.displayName;
            showUserPhoto(card.querySelector('.avatar'), user.photoUrl);

            card.querySelector('button').addEventListener('click', () =>
            {
                if (saveButton.disabled)
                {
                    return;
                }

                form.reset();
                error.textContent = '';
                form.dataset.userId = user.id;
                dialog.showModal();
            });

            list.append(card);
        }
    }
    catch
    {
        list.textContent = 'Не удалось связаться с сервером';
    }
}


async function addProjectMember(projectId, form, error, saveButton)
{
    const userId = form.dataset.userId;

    if (!userId || saveButton.disabled)
    {
        return;
    }

    const roles = new FormData(form).getAll('roles');

    if (roles.length === 0)
    {
        error.textContent = 'Выберите хотя бы одну роль';
        return;
    }

    error.textContent = '';
    saveButton.disabled = true;

    try
    {
        const response = await fetch(`http://127.0.0.1:5134/api/projects/${projectId}/members`,
        {
            method: 'POST',
            headers:
            {
                'Content-Type': 'application/json',
                'X-Requested-With': 'BugTracker'
            },
            credentials: 'include',
            body: JSON.stringify({ userId, roles })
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

            error.textContent = messages[0] || problem?.detail || 'Не удалось добавить участника';
            return;
        }

        window.location.assign(`team.html?id=${projectId}`);
    }
    catch
    {
        error.textContent = 'Не удалось связаться с сервером';
    }
    finally
    {
        saveButton.disabled = false;
    }
}


loadAvailableUsers();
