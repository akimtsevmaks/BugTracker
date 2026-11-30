const loginForm = document.querySelector('.login-form');

loginForm.addEventListener('submit', async event => 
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