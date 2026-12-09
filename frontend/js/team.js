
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

    const rolesDialog = document.getElementById('roles-dialog');
    const rolesForm = document.getElementById('edit-member-roles-form');
    const rolesError = document.getElementById('edit-member-roles-error');
    const saveRolesButton = rolesForm.querySelector('button[type="submit"]');

    rolesForm.addEventListener('submit', event =>
    {
        event.preventDefault();
        changeProjectMemberRoles(projectId, rolesForm, rolesError, saveRolesButton);
    });

    const addMemberLink = document.getElementById('add-project-member-link');
    addMemberLink.href = `add-member.html?id=${projectId}`;
    addMemberLink.hidden = false;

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
            showUserPhoto(card.querySelector('.avatar'), member.photoUrl);
            card.querySelector('.person-roles').textContent = member.roles.map(role => roleNames[role] ?? role).join(', ');
            
            const deleteButton = card.querySelector('[data-delete-project-member]');

            deleteButton.addEventListener('click', () =>
            {
                deleteProjectMember(projectId, member, card, deleteButton);
            });

            const editRolesButton = card.querySelector('[data-edit-member-roles]');

            editRolesButton.addEventListener('click', () =>
            {
                if (saveRolesButton.disabled)
                {
                    return;
                }

                rolesForm.dataset.memberId = member.id;
                rolesError.textContent = '';

                rolesForm.querySelectorAll('input[name="roles"]').forEach(input =>
                {
                    input.checked = member.roles.includes(input.value);
                });

                rolesDialog.showModal();
            });

            teamList.append(card);
        }
    }
    catch
    {
        teamList.textContent = 'Не удалось связаться с сервером';
    }
}


async function deleteProjectMember(projectId, member, card, deleteButton)
{
    if (!window.confirm(`Удалить «${member.displayName}» с проекта?`))
    {
        return;
    }

    deleteButton.disabled = true;

    try
    {
        const response = await fetch(`http://127.0.0.1:5134/api/projects/${projectId}/members/${member.id}`,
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

        if (response.status === 409)
        {
            showPopup('НЕЛЬЗЯ УДАЛИТЬ С ПРОЕКТА: ЕСТЬ ЗАДАЧИ');
            return;
        }

        if (!response.ok)
        {
            const problem = await response.json().catch(() => null);
            showPopup(problem?.detail || 'Не удалось удалить участника');
            return;
        }

        const teamList = card.parentElement;
        card.remove();

        if (teamList.childElementCount === 0)
        {
            teamList.textContent = 'В проекте пока нет участников';
        }
    }
    catch
    {
        showPopup('Не удалось связаться с сервером');
    }
    finally
    {
        deleteButton.disabled = false;
    }
}

async function changeProjectMemberRoles(projectId, form, error, saveButton)
{
    const memberId = form.dataset.memberId;

    if (!memberId || saveButton.disabled)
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
        const response = await fetch(`http://127.0.0.1:5134/api/projects/${projectId}/members/${memberId}`,
        {
            method: 'PATCH',
            headers:
            {
                'Content-Type': 'application/json',
                'X-Requested-With': 'BugTracker'
            },
            credentials: 'include',
            body: JSON.stringify({ roles })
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

            error.textContent = messages[0] || problem?.detail || 'Не удалось изменить роли';
            return;
        }

        window.location.reload();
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


loadProjectTeam();
