async function loadUsers()
{
    const usersList = document.querySelector('.people-list');
    const template = document.getElementById('user-card-template');

    try
    {
        const response = await fetch('http://127.0.0.1:5134/api/users',
        {
            credentials: 'include'
        });

        if (response.status === 401)
        {
            window.location.replace('index.html');
            return;
        }

        if (response.status === 403)
        {
            usersList.textContent = 'Список доступен только администратору';
            return;
        }

        if (!response.ok)
        {
            usersList.textContent = 'Не удалось загрузить пользователей';
            return;
        }

        const users = (await response.json()).filter(user => user.isActive !== false);

        if (users.length === 0)
        {
            usersList.textContent = 'Пользователей пока нет';
            return;
        }

        for (const user of users)
        {
            const card = template.content.firstElementChild.cloneNode(true);

            card.querySelector('h2').textContent = user.displayName;
            showUserPhoto(card.querySelector('.avatar'), user.photoUrl);

            const deleteButton = card.querySelector('[data-delete-user]');
            deleteButton.addEventListener('click', () =>
            {
                deleteUser(user, card, deleteButton);
            });

            const detailsLink = document.createElement('a');
            detailsLink.className = 'button';
            detailsLink.href = `user.html?id=${user.id}`;
            detailsLink.textContent = 'Подробнее';

            card.querySelector('.person-actions').append(detailsLink);

            usersList.append(card);
        }
    }
    catch
    {
        usersList.textContent = 'Не удалось связаться с сервером';
    }
}

async function deleteUser(user, card, deleteButton)
{
    if (deleteButton.disabled || !window.confirm(`Удалить «${user.displayName}» с платформы? Пользователь потеряет доступ к аккаунту.`))
    {
        return;
    }

    deleteButton.disabled = true;

    try
    {
        const response = await fetch(`http://127.0.0.1:5134/api/users/${user.id}`,
        {
            method: 'DELETE',
            headers: { 'X-Requested-With': 'BugTracker' },
            credentials: 'include'
        });

        if (response.status === 401)
        {
            window.location.replace('index.html');
            return;
        }

        if (response.status === 409)
        {
            showPopup('НЕЛЬЗЯ УДАЛИТЬ С ПЛАТФОРМЫ: ЕСТЬ НЕЗАВЕРШЁННЫЕ ЗАДАЧИ');
            return;
        }

        if (!response.ok)
        {
            const problem = await response.json().catch(() => null);
            showPopup(problem?.detail || 'Не удалось удалить пользователя');
            return;
        }

        const usersList = card.parentElement;
        card.remove();

        if (usersList.childElementCount === 0)
        {
            usersList.textContent = 'Пользователей пока нет';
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

if (document.querySelector('.people-list'))
{
    loadUsers();
}

async function loadSelectedUser(userId)
{
    try
    {
        const response = await fetch(`http://127.0.0.1:5134/api/users/${userId}`,
        {
            credentials: 'include'
        });

        if (response.status === 401)
        {
            window.location.replace('index.html');
            return;
        }

        if (response.status === 404)
        {
            showPopup('Пользователь не найден');
            return;
        }

        if (!response.ok)
        {
            showPopup('Не удалось открыть профиль пользователя');
            return;
        }

        const user = await response.json();

        renderAccountProfile(user);
        
        const passwordButton = document.getElementById('profile-password-button');
        const resetForm = document.getElementById('reset-password-form');

        resetForm.dataset.userId = user.id;

        passwordButton.dataset.openDialog = 'reset-password-dialog';
        passwordButton.hidden = false;
    }
    catch
    {
        showPopup('Не удалось связаться с сервером');
    }
}

const selectedUserId = new URLSearchParams(window.location.search).get('id');

if (selectedUserId && document.getElementById('profile-name'))
{
    loadSelectedUser(selectedUserId);
}
