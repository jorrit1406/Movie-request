(() => {
    "use strict";

    const navigationItemClass = "movieRequestsNavItem";
    let activeDialog;

    function getServerAddress() {
        const apiClient = window.ApiClient;
        const address = apiClient?.serverAddress?.() || window.location.origin;
        return address.replace(/\/+$/, "");
    }

    function closeDialog() {
        if (!activeDialog) return;

        document.removeEventListener("keydown", activeDialog.onKeyDown);
        activeDialog.dialog.remove();
        if (activeDialog.previousFocus instanceof HTMLElement) {
            activeDialog.previousFocus.focus();
        }
        activeDialog = undefined;
    }

    function openDialog() {
        if (activeDialog) return;

        const dialog = document.createElement("div");
        dialog.setAttribute("role", "dialog");
        dialog.setAttribute("aria-modal", "true");
        dialog.setAttribute("aria-label", "Movie Requests");
        Object.assign(dialog.style, {
            position: "fixed",
            inset: "0",
            zIndex: "99999",
            display: "flex",
            alignItems: "center",
            justifyContent: "center",
            padding: "12px",
            background: "rgba(0, 0, 0, .4)",
            backdropFilter: "blur(3px)"
        });

        const panel = document.createElement("section");
        Object.assign(panel.style, {
            display: "flex",
            flexDirection: "column",
            width: "min(960px, calc(100vw - 24px))",
            height: "min(740px, 78vh)",
            maxHeight: "calc(100vh - 24px)",
            overflow: "hidden",
            border: "1px solid rgba(255, 255, 255, .12)",
            borderRadius: "12px",
            background: "rgba(16, 18, 24, .96)",
            boxShadow: "0 18px 56px rgba(0, 0, 0, .45)"
        });

        const header = document.createElement("header");
        Object.assign(header.style, {
            display: "flex",
            alignItems: "center",
            justifyContent: "space-between",
            flex: "0 0 auto",
            padding: "10px 14px 10px 20px",
            borderBottom: "1px solid #343a46",
            background: "#1b1e27",
            color: "#f3f4f6"
        });

        const title = document.createElement("strong");
        title.textContent = "Movie Requests";
        header.append(title);

        const closeButton = document.createElement("button");
        closeButton.type = "button";
        closeButton.textContent = "\u00d7";
        closeButton.setAttribute("aria-label", "Close Movie Requests");
        Object.assign(closeButton.style, {
            width: "40px",
            height: "40px",
            border: "0",
            borderRadius: "8px",
            background: "transparent",
            color: "#c5cad3",
            cursor: "pointer",
            fontSize: "30px",
            lineHeight: "1"
        });
        closeButton.addEventListener("mouseenter", () => {
            closeButton.style.background = "#303541";
            closeButton.style.color = "#fff";
        });
        closeButton.addEventListener("mouseleave", () => {
            closeButton.style.background = "transparent";
            closeButton.style.color = "#c5cad3";
        });
        closeButton.addEventListener("click", closeDialog);
        header.append(closeButton);

        const frame = document.createElement("iframe");
        frame.title = "Movie Requests";
        frame.src = `${getServerAddress()}/MovieRequests/page`;
        Object.assign(frame.style, {
            flex: "1",
            minHeight: "0",
            width: "100%",
            border: "0",
            background: "#101218"
        });

        panel.append(header, frame);
        dialog.append(panel);
        dialog.addEventListener("click", event => {
            if (event.target === dialog) closeDialog();
        });

        const onKeyDown = event => {
            if (event.key === "Escape") closeDialog();
        };
        activeDialog = {
            dialog,
            onKeyDown,
            previousFocus: document.activeElement
        };
        document.addEventListener("keydown", onKeyDown);
        document.body.append(dialog);
        closeButton.focus();
    }

    function addNavigationItem() {
        const drawer = document.querySelector(".mainDrawer-scrollContainer");
        if (!drawer || drawer.querySelector(`.${navigationItemClass}`)) return;

        const link = document.createElement("a");
        link.className = `navMenuOption lnkMediaFolder emby-button ${navigationItemClass}`;
        link.href = "#movie-requests";
        link.setAttribute("aria-label", "Movie Requests");
        link.addEventListener("click", event => {
            event.preventDefault();
            openDialog();
        });

        const icon = document.createElement("span");
        icon.className = "navMenuOptionIcon material-icons";
        icon.textContent = "movie";

        const label = document.createElement("span");
        label.className = "sectionName navMenuOptionText";
        label.textContent = "Movie Requests";

        link.append(icon, label);
        drawer.append(link);
    }

    function addProfileMenuItem() {
        const enhancedLink = document.querySelector(
            "#app-user-menu #jellyfinEnhancedUserMenuLink"
        );
        if (!enhancedLink?.parentNode || document.getElementById("movieRequestsUserMenuLink")) return;

        const link = enhancedLink.cloneNode(true);
        link.id = "movieRequestsUserMenuLink";
        link.setAttribute("href", "#");
        link.setAttribute("aria-label", "Movie Requests");

        const svgIcon = link.querySelector("svg");
        if (svgIcon?.parentNode) {
            const icon = document.createElement("span");
            icon.className = "material-icons";
            icon.setAttribute("aria-hidden", "true");
            icon.textContent = "movie";
            svgIcon.parentNode.replaceChild(icon, svgIcon);
        } else {
            const icon = link.querySelector(".material-icons, .navMenuOptionIcon");
            if (icon) icon.textContent = "movie";
        }

        const label = link.querySelector(
            ".MuiListItemText-primary, .navMenuOptionText, .sectionName, .listItemBodyText"
        );
        if (label) label.textContent = "Movie Requests";

        link.addEventListener("click", event => {
            event.preventDefault();
            event.stopPropagation();
            const userMenu = document.getElementById("app-user-menu");
            userMenu?.querySelector(":scope > .MuiBackdrop-root")?.click();
            openDialog();
        });

        enhancedLink.parentNode.insertBefore(link, enhancedLink.nextSibling);
    }

    function initialize() {
        addNavigationItem();
        addProfileMenuItem();

        const observer = new MutationObserver(() => {
            addNavigationItem();
            addProfileMenuItem();
        });
        observer.observe(document.body, { childList: true, subtree: true });
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", initialize, { once: true });
    } else {
        initialize();
    }
})();
