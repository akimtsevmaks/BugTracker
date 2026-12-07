function connectBugComments(projectId, bugId, bug)
{
    const section = document.getElementById('bug-discussion');
    const list = document.getElementById('bug-comments-list');
    const template = document.getElementById('bug-comment-template');
    const form = document.getElementById('bug-comment-form');
    const status = document.getElementById('bug-comment-status');
    const saveButton = form.querySelector('button[type="submit"]');
    const files = form.elements.files;
    const selectedFiles = document.getElementById('bug-selected-files');
    const canComment = bug.actions.includes('comment');
    const canPin = bug.actions.includes('pin');
    const url = `http://127.0.0.1:5134/api/projects/${projectId}/bugs/${bugId}/comments`;
    const dateFormat = new Intl.DateTimeFormat('ru-RU', { dateStyle: 'long' });
    let saving = false;

    section.hidden = false;
    form.hidden = !canComment;

    if (bug.comments.length === 0)
    {
        list.textContent = 'Комментариев пока нет';
    }

    for (const comment of bug.comments)
    {
        const card = template.content.firstElementChild.cloneNode(true);
        const pin = card.querySelector('input');
        const date = card.querySelector('time');
        const attachments = card.querySelector('.comment-files');
        const attachmentList = attachments.querySelector('ul');

        card.querySelector('h3').textContent = comment.authorName;
        card.querySelector('p').textContent = comment.text;
        date.dateTime = comment.createdAt;
        date.textContent = dateFormat.format(new Date(comment.createdAt));
        pin.checked = comment.isPinned;
        pin.disabled = !canPin;
        pin.closest('label').hidden = !canPin && !comment.isPinned;
        attachments.hidden = comment.attachments.length === 0;
        attachments.querySelector('summary').textContent = `Вложения (${comment.attachments.length})`;

        for (const file of comment.attachments)
        {
            const item = document.createElement('li');
            const link = document.createElement('a');
            const icon = document.createElement('img');

            link.className = 'attachment-button';
            link.href = `http://127.0.0.1:5134/api/attachments/${encodeURIComponent(file.id)}`;
            icon.src = '../assets/file.svg';
            icon.alt = '';
            link.append(icon, file.fileName);
            item.append(link);
            attachmentList.append(item);
        }

        pin.addEventListener('change', async () =>
        {
            pin.disabled = true;

            const saved = await sendCommentRequest(`${url}/${comment.id}/pin`, 'PUT',
                JSON.stringify({ pinned: pin.checked }), 'Не удалось изменить закрепление');

            if (!saved)
            {
                pin.checked = comment.isPinned;
                pin.disabled = false;
            }
        });

        list.append(card);
    }

    if (!canComment)
    {
        return;
    }

    files.addEventListener('change', () =>
    {
        const fileList = selectedFiles.querySelector('ul');

        fileList.replaceChildren();
        selectedFiles.hidden = files.files.length === 0;
        selectedFiles.querySelector('summary').textContent = `Файлы (${files.files.length})`;

        selectedFiles.open = !selectedFiles.hidden;

        for (const file of files.files)
        {
            const item = document.createElement('li');
            const row = document.createElement('span');
            const icon = document.createElement('img');

            row.className = 'attachment-button';
            icon.src = '../assets/file.svg';
            icon.alt = '';
            row.append(icon, file.name);
            item.append(row);
            fileList.append(item);
        }
    });

    form.addEventListener('submit', async event =>
    {
        event.preventDefault();

        if (saving)
        {
            return;
        }

        const text = form.elements.comment.value.trim();

        if (!text)
        {
            status.textContent = 'Введите комментарий';
            return;
        }

        const data = new FormData();
        data.append('data', JSON.stringify({ text }));

        for (const file of files.files)
        {
            data.append('files', file);
        }

        saveButton.disabled = true;
        const saved = await sendCommentRequest(url, 'POST', data, 'Не удалось отправить комментарий');

        if (!saved)
        {
            saveButton.disabled = false;
        }
    });

    async function sendCommentRequest(requestUrl, method, body, errorMessage)
    {
        if (saving)
        {
            return false;
        }

        saving = true;
        status.textContent = '';

        const headers = { 'X-Requested-With': 'BugTracker' };

        if (method === 'PUT')
        {
            headers['Content-Type'] = 'application/json';
        }

        try
        {
            const response = await fetch(requestUrl, { method, headers, credentials: 'include', body });

            if (response.status === 401)
            {
                window.location.replace('index.html');
                return true;
            }

            if (!response.ok)
            {
                const problem = await response.json().catch(() => null);
                const messages = Object.values(problem?.errors || {}).flat();

                status.textContent = messages[0] || problem?.detail || errorMessage;
                saving = false;
                return false;
            }

            if (method === 'POST')
            {
                form.reset();
                files.dispatchEvent(new Event('change'));
            }

            window.location.reload();
            return true;
        }
        catch
        {
            status.textContent = 'Не удалось связаться с сервером';
            saving = false;
            return false;
        }
    }
}