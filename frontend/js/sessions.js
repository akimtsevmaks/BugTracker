const loginForm = document.querySelector('.login-form');

loginForm?.addEventListener('submit', async event => 
{
    event.preventDefault();

    const login = loginForm.elements.login.value.trim();
    const password = loginForm.elements.password.value;
    const isAdmin = loginForm.elements.admin.checked;

    if (!login || !password.trim()) 
    {
        showPopup('Введите логин и пароль');
        return;
    } 

    if (password.length > 256) 
    {
        showPopup('Пароль должен быть не длиннее 256 символов');
        return;
    }

    
    let loginPath = '/api/session/login';

    if (isAdmin)
    {
        loginPath = '/api/session/admin/login';
    }

    const loginUrl = 'http://127.0.0.1:5134' + loginPath;


    try
    {
        const response = await fetch(loginUrl,
        {
            method: 'POST',
            headers:
            {
                'Content-Type': 'application/json',
                'X-Requested-With': 'BugTracker'
            },
            credentials: 'include',
            body: JSON.stringify({ login, password })
        });

        if (response.status === 400)
        {
            showPopup('Проверьте заполнение полей');
            return;
        }

        if (response.status === 401)
        {
            showPopup('Неверный логин или пароль');
            return;
        }

        if (!response.ok)
        {
            showPopup('Не удалось войти');
            return;
        }

        window.location.assign(loginForm.action);
    }
    catch
    {
        showPopup('Не удалось связаться с сервером');
    }

});


const logoutButton = document.getElementById('logout-button');

logoutButton?.addEventListener('click', async () =>
{
    logoutButton.disabled = true;

    try
    {
        const response = await fetch('http://127.0.0.1:5134/api/session/logout',
        {
            method: 'POST',
            headers:
            {
                'X-Requested-With': 'BugTracker'
            },
            credentials: 'include'
        });

        if (!response.ok)
        {
            showPopup('Не удалось выйти');
            return;
        }

        window.location.replace('index.html');
    }
    catch
    {
        showPopup('Не удалось связаться с сервером');
    }
    finally
    {
        logoutButton.disabled = false;
    }
});







function renderAccountProfile(profile)
{
    document.getElementById('profile-name').textContent = profile.displayName;
    document.getElementById('profile-login').textContent = profile.login;
    showUserPhoto(document.getElementById('profile-photo'), profile.photoUrl);

    if (profile.registeredAt)
    {
        const registeredAt = document.getElementById('profile-registered-at');
        const dateFormat = new Intl.DateTimeFormat('ru-RU', { dateStyle: 'long' });

        registeredAt.dateTime = profile.registeredAt;
        registeredAt.textContent = dateFormat.format(new Date(profile.registeredAt));
    }
}

async function loadProfile()
{
    const profileName = document.getElementById('profile-name');

    const usersLink = document.getElementById('users-link');

    const adminLinks = document.querySelectorAll('#users-link, #create-project-link');

    if (!profileName && adminLinks.length === 0)
    {
        return;
    }

    if (!profileName && !usersLink)
    {
        return;
    }

    const selectedUserId = new URLSearchParams(window.location.search).get('id');

    if (profileName && selectedUserId)
    {
        return;
    }

    try
    {
        const response = await fetch('http://127.0.0.1:5134/api/session',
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
            showPopup('Не удалось загрузить профиль');
            return;
        }

        const profile = await response.json();

        if (profileName)
        {
            const passwordButton = document.getElementById('profile-password-button');

            if (passwordButton)
            {
                passwordButton.hidden = profile.isAdmin;
            }

            renderAccountProfile(profile);
            
            if (logoutButton)
            {
                logoutButton.hidden = false;
            }
        }

        adminLinks.forEach(link =>
        {
            link.hidden = !profile.isAdmin;
        });
    }
    catch
    {
        showPopup('Не удалось связаться с сервером');
    }
}

loadProfile();


const changePasswordForm = document.getElementById('change-password-form');

changePasswordForm?.addEventListener('submit', async event =>
{
    event.preventDefault();

    const currentPassword = changePasswordForm.elements.currentPassword.value;
    const newPassword = changePasswordForm.elements.newPassword.value;
    const status = document.getElementById('password-status');
    const saveButton = changePasswordForm.querySelector('button[type="submit"]');

    status.textContent = '';
    saveButton.disabled = true;

    try
    {
        const response = await fetch('http://127.0.0.1:5134/api/session/password',
        {
            method: 'POST',
            headers:
            {
                'Content-Type': 'application/json',
                'X-Requested-With': 'BugTracker'
            },
            credentials: 'include',
            body: JSON.stringify({ currentPassword, newPassword })
        });

        if (!response.ok)
        {
            const error = await response.json().catch(() => null);
            const messages = Object.values(error?.errors || {}).flat();
            status.textContent = messages[0] || error?.detail || 'Не удалось изменить пароль';
            return;
        }

        changePasswordForm.reset();
        changePasswordForm.closest('dialog').close();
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






const resetPasswordForm = document.getElementById('reset-password-form');

resetPasswordForm?.addEventListener('submit', async event =>
{
    event.preventDefault();

    const userId = resetPasswordForm.dataset.userId;

    if (!userId)
    {
        return;
    }

    const password = resetPasswordForm.elements.password.value;
    const status = document.getElementById('reset-password-status');
    const saveButton = resetPasswordForm.querySelector('button[type="submit"]');

    status.textContent = '';
    saveButton.disabled = true;

    try
    {
        const response = await fetch(`http://127.0.0.1:5134/api/users/${userId}/reset`,
        {
            method: 'POST',
            headers:
            {
                'Content-Type': 'application/json',
                'X-Requested-With': 'BugTracker'
            },
            credentials: 'include',
            body: JSON.stringify({ password })
        });

        if (response.status === 401)
        {
            window.location.replace('index.html');
            return;
        }

        if (response.status === 404)
        {
            status.textContent = 'Пользователь не найден';
            return;
        }

        if (!response.ok)
        {
            const error = await response.json().catch(() => null);
            const messages = Object.values(error?.errors || {}).flat();
            status.textContent = messages[0] || error?.detail || 'Не удалось сбросить пароль';
            return;
        }

        resetPasswordForm.reset();
        resetPasswordForm.closest('dialog').close();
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
