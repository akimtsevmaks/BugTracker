async function loadDeveloperWorkload()
{
    const list = document.getElementById('developer-workload-list');
    const template = document.getElementById('developer-workload-template');
    const total = document.getElementById('workload-bug-count');
    const projectId = new URLSearchParams(window.location.search).get('id');

    if (!projectId)
    {
        list.textContent = 'Сначала откройте проект';
        return;
    }

    const projectUrl = `http://127.0.0.1:5134/api/projects/${projectId}`;
    const developers = [];
    const limit = 100;

    try
    {
        for (let offset = 0; ; offset += limit)
        {
            const response = await fetch(`${projectUrl}/load?offset=${offset}&limit=${limit}`,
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
                list.textContent = 'Загрузка доступна тимлиду проекта';
                return;
            }

            if (!response.ok)
            {
                list.textContent = 'Не удалось загрузить список разработчиков';
                return;
            }

            const page = await response.json();
            developers.push(...page);

            if (page.length < limit)
            {
                break;
            }
        }

        const projectResponse = await fetch(projectUrl, { credentials: 'include' });

        if (projectResponse.status === 401)
        {
            window.location.replace('index.html');
            return;
        }

        if (projectResponse.ok)
        {
            const { counts } = await projectResponse.json();
            total.textContent = counts.waiting + counts.inWork + counts.onReview + counts.closed;
        }

        if (developers.length === 0)
        {
            list.textContent = 'В проекте пока нет разработчиков';
            return;
        }

        for (const developer of developers)
        {
            const card = template.content.firstElementChild.cloneNode(true);
            card.querySelector('h2').textContent = developer.displayName;
            card.querySelector('.workload-in-work').textContent = developer.inWork;
            card.querySelector('.workload-on-review').textContent = developer.onReview;
            card.querySelector('.workload-closed').textContent = developer.closed;
            card.querySelector('.workload-deadline').textContent =
                developer.nearestDeadline?.split('-').reverse().join('.') ?? '—';

            const details = card.querySelector('.person-actions a');
            details.href = `developer.html?id=${projectId}&memberId=${developer.memberId}`;
            list.append(card);
        }
    }
    catch
    {
        list.textContent = 'Не удалось загрузить данные о разработчиках';
    }
}

loadDeveloperWorkload();