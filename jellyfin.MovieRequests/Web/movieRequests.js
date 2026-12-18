(() => {
    "use strict";

    const apiRoot = "/MovieRequests";
    const searchInput = document.getElementById("searchInput");
    const searchResults = document.getElementById("searchResults");
    const libraryResults = document.getElementById("libraryResults");
    const libraryResultsSection = document.getElementById("libraryResultsSection");
    const suggestionResultsSection = document.getElementById("suggestionResultsSection");
    const searchMessage = document.getElementById("searchMessage");
    const listMessage = document.getElementById("listMessage");
    const suggestionsList = document.getElementById("suggestionsList");
    const reportedList = document.getElementById("reportedList");
    const doneList = document.getElementById("doneList");
    const suggestionsCount = document.getElementById("suggestionsCount");
    const reportedCount = document.getElementById("reportedCount");
    const doneCount = document.getElementById("doneCount");
    const requestTabs = Array.from(document.querySelectorAll(".request-tab"));
    const tabPanels = {
        suggestions: document.getElementById("suggestionsPanel"),
        reported: document.getElementById("reportedPanel"),
        done: document.getElementById("donePanel")
    };
    const refreshButton = document.getElementById("refreshButton");
    let searchTimer;
    let searchController;
    let isAdministrator = false;

    function serverAddress() {
        const apiClient = window.ApiClient || window.parent?.ApiClient;
        const address = apiClient?.serverAddress?.() || window.location.origin;
        return address.replace(/\/+$/, "");
    }

    function accessToken() {
        const apiClient = window.ApiClient || window.parent?.ApiClient;
        return apiClient?.accessToken?.() || "";
    }

    async function api(path, options = {}) {
        const headers = new Headers(options.headers || {});
        const token = accessToken();
        if (token) {
            headers.set("X-Emby-Token", token);
        }
        if (options.body) {
            headers.set("Content-Type", "application/json");
        }

        const response = await fetch(`${serverAddress()}${apiRoot}${path}`, {
            ...options,
            headers
        });
        const contentType = response.headers.get("content-type") || "";
        const body = contentType.includes("json") ? await response.json() : null;
        if (!response.ok) {
            const error = new Error(body?.detail || body?.title || `Request failed (${response.status}).`);
            error.status = response.status;
            throw error;
        }
        return body;
    }

    function showMessage(element, message, isError = false) {
        element.textContent = message;
        element.classList.toggle("error", isError);
    }

    function element(tag, className, text) {
        const node = document.createElement(tag);
        if (className) node.className = className;
        if (text !== undefined) node.textContent = text;
        return node;
    }

    function moviePoster(url, title, className) {
        if (!url) {
            return element("div", `poster-placeholder ${className || ""}`);
        }
        const image = element("img", className || "");
        image.src = url;
        image.alt = `Poster for ${title}`;
        image.loading = "lazy";
        image.onerror = () => image.replaceWith(element("div", "poster-placeholder"));
        return image;
    }

    function renderSearchResults(search) {
        const libraryMovies = search?.libraryMovies || [];
        const suggestions = search?.suggestions || [];

        libraryResults.replaceChildren();
        libraryResultsSection.hidden = libraryMovies.length === 0;
        for (const movie of libraryMovies) {
            const result = element("article", "library-result");
            const info = element("div");
            info.append(element("p", "", movie.title));
            if (movie.year) {
                info.append(element("p", "year", movie.year));
            }
            result.append(info);
            result.append(element("span", "library-status", "Available"));
            libraryResults.append(result);
        }

        searchResults.replaceChildren();
        suggestionResultsSection.hidden = suggestions.length === 0;

        for (const movie of suggestions) {
            const card = element("article", "movie-result");
            card.append(moviePoster(movie.posterUrl, movie.title));
            const info = element("div", "movie-info");
            info.append(element("h3", "", movie.title));
            info.append(element("p", "year", movie.year ?? "Release year unknown"));
            const select = element("button", "button button-primary", "Request movie");
            select.type = "button";
            select.addEventListener("click", () => submitRequest(movie, select));
            info.append(select);
            card.append(info);
            searchResults.append(card);
        }
    }

    async function searchMovies(query) {
        searchController?.abort();
        searchController = new AbortController();
        if (query.length < 2) {
            renderSearchResults(null);
            showMessage(searchMessage, query ? "Enter at least 2 characters to search." : "");
            return;
        }

        showMessage(searchMessage, "Searching your Jellyfin library...");
        try {
            const search = await api(`/search?query=${encodeURIComponent(query)}`, {
                signal: searchController.signal
            });
            renderSearchResults(search);
            const libraryCount = search?.libraryMovies?.length || 0;
            const suggestionCount = search?.suggestions?.length || 0;
            if (libraryCount) {
                showMessage(
                    searchMessage,
                    `Found ${libraryCount} ${libraryCount === 1 ? "movie" : "movies"} in Jellyfin. TMDb suggestions were skipped.`);
            } else if (suggestionCount) {
                showMessage(searchMessage, "No Jellyfin matches; TMDb suggestions are shown below.");
            } else {
                showMessage(searchMessage, "No matching movies found.");
            }
        } catch (error) {
            if (error.name !== "AbortError") {
                renderSearchResults(null);
                showMessage(searchMessage, error.message, true);
            }
        }
    }

    async function submitRequest(movie, button) {
        button.disabled = true;
        showMessage(searchMessage, `Checking Jellyfin and requesting ${movie.title}...`);
        try {
            await api("/request", {
                method: "POST",
                body: JSON.stringify({ tmDbId: movie.tmDbId })
            });
            showMessage(searchMessage, `${movie.title} was added to the request list.`);
            searchInput.value = "";
            renderSearchResults(null);
            await loadRequests();
        } catch (error) {
            showMessage(searchMessage, error.message, true);
            button.disabled = false;
        }
    }

    function activateTab(tabName, focusTab = false) {
        for (const tab of requestTabs) {
            const isSelected = tab.dataset.tab === tabName;
            tab.setAttribute("aria-selected", String(isSelected));
            tab.tabIndex = isSelected ? 0 : -1;
            if (isSelected && focusTab) tab.focus();
        }
        for (const [name, panel] of Object.entries(tabPanels)) {
            panel.hidden = name !== tabName;
        }
    }

    function createProblemReportForm(request, onClose) {
        const form = element("form", "problem-report-form");
        const label = element("label", "", "Describe the problem");
        const details = element("textarea");
        details.id = `reportDetails-${request.id}`;
        details.name = "details";
        details.required = true;
        details.maxLength = 1000;
        details.setAttribute("aria-label", `Problem details for ${request.title}`);
        details.placeholder = "Tell us what is wrong with this request.";
        label.htmlFor = details.id;

        const message = element("p", "message");
        const actions = element("div", "problem-report-actions");
        const cancel = element("button", "button button-secondary", "Cancel");
        cancel.type = "button";
        cancel.addEventListener("click", onClose);
        const submit = element("button", "button button-primary", "Submit report");
        submit.type = "submit";
        actions.append(cancel, submit);
        form.append(label, details, message, actions);

        form.addEventListener("submit", async event => {
            event.preventDefault();
            if (!form.reportValidity()) return;
            if (!details.value.trim()) {
                showMessage(message, "Please describe the problem.", true);
                details.focus();
                return;
            }

            submit.disabled = true;
            cancel.disabled = true;
            try {
                await api(`/request/${encodeURIComponent(request.id)}/report`, {
                    method: "POST",
                    body: JSON.stringify({ details: details.value.trim() })
                });
                await loadRequests();
                activateTab("reported");
            } catch (error) {
                showMessage(message, error.message, true);
                submit.disabled = false;
                cancel.disabled = false;
            }
        });
        return form;
    }

    function renderRequestCard(request, allowReport) {
        const card = element("article", "request-card");
        card.append(moviePoster(request.posterUrl, request.title));

        const info = element("div", "request-info");
        const titleRow = element("div", "request-title-row");
        titleRow.append(element("h3", "", request.title));
        if (request.isCompleted) {
            titleRow.append(element("span", "badge", "Completed"));
        }
        info.append(titleRow);
        const meta = request.year ? `${request.year} · ` : "";
        info.append(element("p", "request-meta", `${meta}Requested by ${request.username || request.requestedBy}`));
        card.append(info);

        const actions = element("div", "request-actions");
        const like = element(
            "button",
            `button button-reaction button-like${request.votedByCurrentUser ? " is-selected" : ""}`,
            `${request.votedByCurrentUser ? "Liked" : "Like"} · ${request.votes}`);
        like.type = "button";
        like.disabled = request.isCompleted;
        like.setAttribute("aria-pressed", String(request.votedByCurrentUser));
        like.setAttribute("aria-label", `Like ${request.title}, ${request.votes} likes`);

        const dislike = element(
            "button",
            `button button-reaction button-dislike${request.dislikedByCurrentUser ? " is-selected" : ""}`,
            `${request.dislikedByCurrentUser ? "Disliked" : "Dislike"} · ${request.dislikes}`);
        dislike.type = "button";
        dislike.disabled = request.isCompleted;
        dislike.setAttribute("aria-pressed", String(request.dislikedByCurrentUser));
        dislike.setAttribute("aria-label", `Dislike ${request.title}, ${request.dislikes} dislikes`);
        const setReactionDisabled = disabled => {
            like.disabled = disabled || request.isCompleted;
            dislike.disabled = disabled || request.isCompleted;
        };
        like.addEventListener("click", async () => {
            setReactionDisabled(true);
            try {
                const method = request.votedByCurrentUser ? "DELETE" : "POST";
                await api(`/vote/${encodeURIComponent(request.id)}`, { method });
                await loadRequests();
            } catch (error) {
                showMessage(listMessage, error.message, true);
            } finally {
                if (card.isConnected) setReactionDisabled(false);
            }
        });
        dislike.addEventListener("click", async () => {
            setReactionDisabled(true);
            try {
                if (request.dislikedByCurrentUser) {
                    await api(`/vote/${encodeURIComponent(request.id)}`, { method: "DELETE" });
                } else {
                    await api(`/dislike/${encodeURIComponent(request.id)}`, { method: "POST" });
                }
                await loadRequests();
            } catch (error) {
                showMessage(listMessage, error.message, true);
            } finally {
                if (card.isConnected) setReactionDisabled(false);
            }
        });
        actions.append(like);
        actions.append(dislike);

        if (allowReport) {
            const report = element("button", "button button-secondary", "Report problem");
            report.type = "button";
            report.addEventListener("click", () => {
                report.disabled = true;
                const form = createProblemReportForm(request, () => {
                    form.remove();
                    report.disabled = false;
                });
                card.append(form);
                form.querySelector("textarea").focus();
            });
            actions.append(report);
        }

        if (isAdministrator) {
            if (!request.isCompleted) {
                const complete = element("button", "button button-secondary", "Mark completed");
                complete.type = "button";
                complete.addEventListener("click", async () => {
                    complete.disabled = true;
                    try {
                        await api(`/request/${encodeURIComponent(request.id)}/completed`, { method: "PUT" });
                        await loadRequests();
                        activateTab("done");
                    } catch (error) {
                        showMessage(listMessage, error.message, true);
                        complete.disabled = false;
                    }
                });
                actions.append(complete);
            }

            const remove = element("button", "button button-danger", "Delete");
            remove.type = "button";
            remove.addEventListener("click", async () => {
                if (!window.confirm(`Delete the request for "${request.title}"?`)) return;
                remove.disabled = true;
                try {
                    await api(`/request/${encodeURIComponent(request.id)}`, { method: "DELETE" });
                    await loadRequests();
                } catch (error) {
                    showMessage(listMessage, error.message, true);
                    remove.disabled = false;
                }
            });
            actions.append(remove);
        }

        card.append(actions);
        return card;
    }

    function renderRequestList(container, requests, emptyMessage, allowReport) {
        container.replaceChildren();
        if (!requests.length) {
            container.append(element("div", "empty-state", emptyMessage));
            return;
        }

        for (const request of requests) {
            container.append(renderRequestCard(request, allowReport));
        }
    }

    function renderProblemReports(reports) {
        reportedList.replaceChildren();
        if (!reports.length) {
            reportedList.append(element("div", "empty-state", "No problems have been reported."));
            return;
        }

        for (const report of reports) {
            const card = element("article", "problem-card");
            const heading = element("div", "problem-heading");
            const year = report.year ? ` (${report.year})` : "";
            heading.append(element("h3", "", `${report.title}${year}`));
            heading.append(element("p", "problem-report-meta", `Reported by ${report.reportedBy} · ${new Date(report.created).toLocaleDateString()}`));
            card.append(heading);
            card.append(element("p", "problem-report-details", report.details));

            if (isAdministrator) {
                const actions = element("div", "problem-report-actions");
                const resolve = element("button", "button button-secondary", "Mark resolved");
                resolve.type = "button";
                resolve.addEventListener("click", async () => {
                    resolve.disabled = true;
                    try {
                        await api(`/report/${encodeURIComponent(report.id)}/resolved`, { method: "PUT" });
                        await loadRequests();
                    } catch (error) {
                        showMessage(listMessage, error.message, true);
                        resolve.disabled = false;
                    }
                });
                actions.append(resolve);
                card.append(actions);
            }

            reportedList.append(card);
        }
    }

    function renderRequests(requests, reports) {
        const reportedRequestIds = new Set(reports.map(report => report.requestId.toLowerCase()));
        const suggestions = requests.filter(request =>
            !request.isCompleted && !reportedRequestIds.has(request.id.toLowerCase()));
        const done = requests.filter(request => request.isCompleted);

        suggestionsCount.textContent = String(suggestions.length);
        reportedCount.textContent = String(reports.length);
        doneCount.textContent = String(done.length);
        renderRequestList(
            suggestionsList,
            suggestions,
            "No movie suggestions yet. Search for a movie to request it.",
            true);
        renderProblemReports(reports);
        renderRequestList(doneList, done, "No completed requests yet.", false);
    }

    async function loadRequests() {
        showMessage(listMessage, "Loading requests...");
        try {
            const [requests, reports] = await Promise.all([
                api("/list"),
                api("/reports")
            ]);
            renderRequests(requests || [], reports || []);
            showMessage(listMessage, "");
        } catch (error) {
            showMessage(listMessage, error.message, true);
        }
    }

    async function loadCapabilities() {
        try {
            const capabilities = await api("/capabilities");
            isAdministrator = capabilities?.isAdministrator === true;
        } catch (error) {
            showMessage(listMessage, error.message, true);
        }
    }

    searchInput.addEventListener("input", () => {
        window.clearTimeout(searchTimer);
        const query = searchInput.value.trim();
        searchTimer = window.setTimeout(() => searchMovies(query), 500);
    });
    for (const tab of requestTabs) {
        tab.addEventListener("click", () => activateTab(tab.dataset.tab));
    }
    requestTabs.forEach((tab, index) => {
        tab.addEventListener("keydown", event => {
            if (event.key !== "ArrowLeft" && event.key !== "ArrowRight") return;
            event.preventDefault();
            const direction = event.key === "ArrowRight" ? 1 : -1;
            const nextIndex = (index + direction + requestTabs.length) % requestTabs.length;
            activateTab(requestTabs[nextIndex].dataset.tab, true);
        });
    });
    refreshButton.addEventListener("click", loadRequests);

    loadCapabilities().then(loadRequests);
})();
