
async function loadDeveloperProfile()
{
    const params = new URLSearchParams(window.location.search);
    const projectId = params.get('id');
    const memberId = params.get('memberId');
    const status = document.getElementById('developer-status');
    const overview = document.getElementById('developer-overview');
    const bugList = document.getElementById('developer-bug-list');
    const template = document.getElementById('developer-bug-template');
    const limit = 100;
    let developer;

    if (!projectId || !memberId)
    {
        status.textContent = 'Откройте разработчика из списка загрузки';
        return;
    }

    try
    {
        for (let offset = 0; ; offset += limit)
        {
            const response = await fetch(
                `http://127.0.0.1:5134/api/projects/${encodeURIComponent(projectId)}/load?offset=${offset}&limit=${limit}`,
                { credentials: 'include' }
            );

            if (response.status === 401)
            {
                window.location.replace('index.html');
                return;
            }

            if (response.status === 403)
            {
                status.textContent = 'Загрузка доступна тимлиду проекта';
                return;
            }

            if (!response.ok)
            {
                status.textContent = 'Не удалось загрузить профиль разработчика';
                return;
            }

            const developers = await response.json();
            developer = developers.find(item => item.memberId === memberId);

            if (developer || developers.length < limit)
            {
                break;
            }
        }

        if (!developer)
        {
            status.textContent = 'Разработчик не найден в этом проекте';
            return;
        }

        document.getElementById('developer-name').textContent = developer.displayName;
        showUserPhoto(overview.querySelector('.profile-photo'), developer.photoUrl);
        document.getElementById('developer-in-work').textContent = developer.inWork;
        document.getElementById('developer-on-review').textContent = developer.onReview;
        document.getElementById('developer-closed').textContent = developer.closed;
        overview.hidden = false;
        bugList.hidden = false;
        status.hidden = true;

        const filter = new URLSearchParams({ assigneeId: developer.memberId });
        await loadProjectBugs(filter.toString(), bugList, template);

        const cards = Array.from(bugList.querySelectorAll('.bug-card'));
        const buttons = document.querySelectorAll('[data-developer-bug-sort]');

        document.getElementById('developer-filters').hidden = cards.length === 0;
        let selectedState = null;

        buttons.forEach(button =>
        {
            button.addEventListener('click', () =>
            {
                const state = button.dataset.developerBugSort;
                selectedState = selectedState === state ? null : state;

                buttons.forEach(item =>
                {
                    item.setAttribute('aria-pressed', String(item.dataset.developerBugSort === selectedState));
                });

                const visibleCards = selectedState === null
                    ? cards
                    : cards.filter(card => card.dataset.state === selectedState);

                bugList.replaceChildren(...visibleCards);

                if (visibleCards.length === 0)
                {
                    bugList.textContent = 'Багов с таким статусом нет';
                }
            });
        });
    }
    catch
    {
        status.hidden = false;
        status.textContent = 'Не удалось загрузить профиль разработчика';
    }
}

loadDeveloperProfile();
