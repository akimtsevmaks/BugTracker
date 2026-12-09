const createUserForm = document.getElementById('create-user-form');
const createUserStatus = document.getElementById('create-user-status');
const photoInput = createUserForm.elements.photo;
const selectedPhoto = document.getElementById('selected-user-photo');

document.getElementById('attach-user-photo').addEventListener('click', () =>
{
    photoInput.click();
});

photoInput.addEventListener('change', () =>
{
    const photo = photoInput.files[0];
    selectedPhoto.textContent = photo?.name ?? '';
    createUserStatus.textContent = getPhotoError(photo);
});

const generatePasswordButton = document.getElementById('generate-password-button');

generatePasswordButton.addEventListener('click', async () =>
{
    const characters = 'ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_';
    const randomBytes = crypto.getRandomValues(new Uint8Array(20));
    const password = Array.from(randomBytes, byte => characters[byte % characters.length]).join('');

    createUserForm.elements.password.value = password;
    generatePasswordButton.disabled = true;

    try
    {
        await navigator.clipboard.writeText(password);
        createUserStatus.textContent = 'Пароль скопирован';
    }
    catch
    {
        createUserStatus.textContent = 'Пароль сгенерирован, но скопировать его не удалось';
    }
    finally
    {
        generatePasswordButton.disabled = false;
    }
});

function getLoginError(value)
{
    const login = value.trim();

    if (login.length < 6)
    {
        return 'Логин должен содержать минимум 6 символов';
    }

    if (!login)
    {
        return 'Введите логин';
    }

    if (login.length > 64)
    {
        return 'Логин должен быть не длиннее 64 символов';
    }

    if (!/^[\p{L}\p{Nd}._-]+$/u.test(login))
    {
        return 'В логине разрешены буквы, цифры, точка, дефис и подчёркивание';
    }

    return '';
}

function getPasswordError(password)
{
    if (!password.trim())
    {
        return 'Введите пароль';
    }

    if (password.length < 8 || password.length > 128)
    {
        return 'Пароль должен содержать от 8 до 128 символов';
    }

    return '';
}

function getPhotoError(photo)
{
    if (photo && (photo.size === 0 || photo.size > 3 * 1024 * 1024 ||
        (photo.type && photo.type !== 'image/png' && photo.type !== 'image/jpeg')))
    {
        return 'Выберите один файл PNG или JPEG размером до 3 МиБ';
    }

    return '';
}

createUserForm.addEventListener('input', event =>
{
    const field = event.target;

    if (field.name === 'login')
    {
        createUserStatus.textContent = getLoginError(field.value);
    }

    if (field.name === 'password')
    {
        createUserStatus.textContent = getPasswordError(field.value);
    }
});




createUserForm.addEventListener('submit', async event =>
{
    event.preventDefault();

    const firstName = createUserForm.elements.firstName.value.trim();
    const lastName = createUserForm.elements.lastName.value.trim();
    const middleName = createUserForm.elements.middleName.value.trim();
    const login = createUserForm.elements.login.value.trim();
    const password = createUserForm.elements.password.value;
    const photo = photoInput.files[0];

    if (!firstName || !lastName)
    {
        createUserStatus.textContent = 'Введите имя и фамилию';
        return;
    }

    const displayName = [lastName, firstName, middleName].filter(Boolean).join(' ');

    if (displayName.length > 128)
    {
        createUserStatus.textContent = 'ФИО должно быть не длиннее 128 символов';
        return;
    }

    const fieldError = getLoginError(login) || getPasswordError(password) || getPhotoError(photo);

    if (fieldError)
    {
        createUserStatus.textContent = fieldError;
        return;
    }

    const saveButton = createUserForm.querySelector('button[type="submit"]');

    if (saveButton.disabled)
    {
        return;
    }

    createUserStatus.textContent = '';
    saveButton.disabled = true;

    try
    {
        const headers = { 'X-Requested-With': 'BugTracker' };
        let body;

        if (photo)
        {
            const formData = new FormData();
            formData.append('login', login);
            formData.append('displayName', displayName);
            formData.append('password', password);
            formData.append('photo', photo);
            body = formData;
        }
        else
        {
            headers['Content-Type'] = 'application/json';
            body = JSON.stringify({ login, displayName, password });
        }

        const response = await fetch('http://127.0.0.1:5134/api/users',
        {
            method: 'POST',
            headers,
            credentials: 'include',
            body
        });

        if (response.status === 401)
        {
            window.location.replace('index.html');
            return;
        }

        if (response.status === 413)
        {
            createUserStatus.textContent = 'Фото должно быть размером до 3 МиБ';
            return;
        }

        if (!response.ok)
        {
            const error = await response.json().catch(() => null);
            const messages = Object.values(error?.errors || {}).flat();
            createUserStatus.textContent = messages[0] || error?.detail || 'Не удалось создать пользователя';
            return;
        }

        window.location.assign(createUserForm.action);
    }
    catch
    {
        createUserStatus.textContent = 'Не удалось связаться с сервером';
    }
    finally
    {
        saveButton.disabled = false;
    }
});
