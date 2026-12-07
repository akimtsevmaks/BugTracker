
async function loadNotifications()
{
    const list = document.getElementById('notification-list');
    const template = document.getElementById('notification-template');
    const limit = 100;
    const dateFormat = new Intl.DateTimeFormat('ru-RU',
    {
        dateStyle: 'short',
        timeStyle: 'short'
    });


    const readObserver = new IntersectionObserver(entries =>
    {
        entries.forEach(entry =>
        {
            if (!entry.isIntersecting)
            {
                return;
            }

            readObserver.unobserve(entry.target);

            fetch(`http://127.0.0.1:5134/api/notifications/${entry.target.dataset.notificationId}/read`,
            {
                method: 'POST',
                headers: { 'X-Requested-With': 'BugTracker' },
                credentials: 'include',
                keepalive: true
            }).catch(() => null);
        });
    });
    
    try
    {
        for (let offset = 0; ; offset += limit)
        {
            const response = await fetch(`http://127.0.0.1:5134/api/notifications?offset=${offset}&limit=${limit}`,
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
                list.textContent = 'Не удалось загрузить уведомления';
                return;
            }

            const notifications = await response.json();

            for (const notification of notifications)
            {
                const card = template.content.firstElementChild.cloneNode(true);
                const date = card.querySelector('time');

                card.querySelector('h2').textContent = notification.text;
                date.dateTime = notification.createdAt;
                date.textContent = dateFormat.format(new Date(notification.createdAt));

                list.append(card);

                if (!notification.isRead)
                {
                    card.classList.add('is-unread');
                    card.dataset.notificationId = notification.id;
                    readObserver.observe(card);
                }
            }

            if (notifications.length < limit)
            {
                break;
            }
        }

        if (list.childElementCount === 0)
        {
            list.textContent = 'Уведомлений пока нет';
        }
    }
    catch
    {
        list.textContent = 'Не удалось загрузить уведомления';
    }
}

loadNotifications();

const notificationSettings = document.querySelector('.notification-settings');
const savedChannels = JSON.parse(localStorage.getItem('notification-channels') || '[]');

notificationSettings.querySelectorAll('[name=channels]').forEach(checkbox =>
{
    checkbox.checked = savedChannels.includes(checkbox.value);
});

notificationSettings.addEventListener('submit', event =>
{
    event.preventDefault();

    const channels = Array.from(
        notificationSettings.querySelectorAll('[name=channels]:checked'),
        checkbox => checkbox.value
    );

    localStorage.setItem('notification-channels', JSON.stringify(channels));
    showPopup('НАСТРОЙКИ СОХРАНЕНЫ!');
});