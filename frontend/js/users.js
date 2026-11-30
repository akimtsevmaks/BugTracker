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

        const users = await response.json();

        for (const user of users)
        {
            const card = template.content.firstElementChild.cloneNode(true);

            card.querySelector('h2').textContent = user.displayName;
            card.querySelector('.person-roles').textContent = `Логин: ${user.login}`;

            usersList.append(card);
        }
    }
    catch
    {
        usersList.textContent = 'Не удалось связаться с сервером';
    }
}

loadUsers();