(function () {
    "use strict";

    const COMPONENT_SELECTOR = ".attachment-component";
    const attachmentGrids = new Set();
    const previewObjectUrls = new Set();

    // Keep preview URLs alive while their preview tabs are open.
    // Release them when the current page is unloaded.
    window.addEventListener("pagehide", () => {
        previewObjectUrls.forEach(url => URL.revokeObjectURL(url));
        previewObjectUrls.clear();
    });

    async function initialiseAttachmentGrid(container) {
        if (container.dataset.initialised === "true") return;

        container.dataset.initialised = "true";
        attachmentGrids.add(container);

        const head = container.querySelector("[data-attachment-head]");
        const body = container.querySelector("[data-attachment-body]");
        const hidden = container.querySelector("[data-attachment-json]");
        const modal = container.querySelector("[data-attachment-modal]");
        const limitsContainer = container.querySelector(
            "[data-attachment-file-limits]"
        );
        const modalError = container.querySelector(
            "[data-attachment-modal-error]"
        );
        const validation = container.querySelector(
            "[data-attachment-validation]"
        );

        let config = null;

        // --------------------------------------------------
        // GENERAL MESSAGES
        // --------------------------------------------------

        function showError(message) {
            if (!validation) return;

            validation.textContent = message;
            validation.hidden = false;
        }

        function clearError() {
            if (!validation) return;

            validation.textContent = "";
            validation.hidden = true;
        }

        function showModalError(message) {
            if (modalError) {
                modalError.textContent = message;
                modalError.style.display = "block";
            }

            openModal();
        }

        function clearModalError() {
            if (!modalError) return;

            modalError.textContent = "";
            modalError.style.display = "none";
        }

        function getHeader(field) {
            return config.headers.find(
                header => header.field === field
            );
        }

        // --------------------------------------------------
        // FILE VALIDATION
        // --------------------------------------------------

        function getFileRules(file) {
            if (!config.fileRestrictions?.enabled) {
                return { allowed: true };
            }

            const dotIndex = file.name.lastIndexOf(".");
            const extension = dotIndex >= 0
                ? file.name.substring(dotIndex).toLowerCase()
                : "";

            for (const type of config.fileRestrictions.fileTypes || []) {
                const extensions = (type.extensions || []).map(value => {
                    const normalized = value.toLowerCase();

                    return normalized.startsWith(".")
                        ? normalized
                        : "." + normalized;
                });

                if (extensions.includes(extension)) {
                    const maxBytes = Number(type.maxSizeMB) * 1024 * 1024;

                    if (file.size > maxBytes) {
                        return {
                            allowed: false,
                            message: `${file.name} exceeds the maximum permitted size of ${type.maxSizeMB} MB.`,
                            fileName: file.name,
                            maxSize: type.maxSizeMB
                        };
                    }

                    return { allowed: true };
                }
            }

            return {
                allowed: false,
                message: `The file format ${extension || "(unknown)"} is not permitted.`,
                fileName: file.name
            };
        }

        // --------------------------------------------------
        // FILE RESTRICTIONS TABLE
        // --------------------------------------------------

        function renderFileRestrictions() {
            if (!limitsContainer) return;

            const restrictions = config.fileRestrictions;

            limitsContainer.innerHTML = "";

            if (!restrictions?.enabled) {
                limitsContainer.innerHTML = `
                    <tr>
                        <td colspan="3" class="text-center">
                            File restrictions are currently disabled.
                        </td>
                    </tr>
                `;
                return;
            }

            (restrictions.fileTypes || []).forEach(type => {
                const tr = document.createElement("tr");

                const name = document.createElement("td");
                name.textContent = type.name;

                const extensions = document.createElement("td");
                extensions.textContent =
                    (type.extensions || []).join(", ");

                const size = document.createElement("td");

                const badge = document.createElement("span");
                badge.className = "attachment-file-size-badge";
                badge.textContent = `${type.maxSizeMB} MB`;

                size.appendChild(badge);

                tr.append(name, extensions, size);
                limitsContainer.appendChild(tr);
            });
        }

        // --------------------------------------------------
        // EXISTING FILE INFORMATION
        // --------------------------------------------------

        function rowExistingFileName(input) {
            const row = input.closest(
                "tr[data-attachment-row]"
            );

            return row?._existingFileName || "";
        }

        // --------------------------------------------------
        // CREATE GRID CELLS
        // --------------------------------------------------

        function createCell(header, record) {
            const td = document.createElement("td");
            const value = record?.[header.field];

            switch (header.type) {

                // SHOW BUTTON
                case "show": {
                    const button = document.createElement("button");

                    button.type = "button";
                    button.className =
                        "btn btn-info btn-sm attachment-show-button";

                    button.innerHTML =
                        '<i class="fas fa-eye"></i>';

                    button.addEventListener("click", () => {
                        const row = button.closest(
                            "tr[data-attachment-row]"
                        );

                        const fileHeaderIndex = config.headers.findIndex(
                            item => item.type === "file"
                        );

                        const fileInput =
                            row?.children[fileHeaderIndex]?._input;

                        const selectedFile = fileInput?.files?.[0];

                        if (selectedFile) {
                            const previewUrl =
                                URL.createObjectURL(selectedFile);

                            const previewWindow = window.open(
                                previewUrl,
                                "_blank"
                            );

                            if (!previewWindow) {
                                URL.revokeObjectURL(previewUrl);
                                showError(
                                    "Please allow pop-ups to preview the attachment."
                                );
                            } else {
                                previewObjectUrls.add(previewUrl);
                            }

                            return;
                        }

                        if (row?._existingUrl) {
                            window.open(
                                row._existingUrl,
                                "_blank",
                                "noopener"
                            );
                            return;
                        }

                        showError(
                            "Please select an attachment file first."
                        );
                    });

                    td.className = "text-center";
                    td.appendChild(button);
                    break;
                }

                // ATTACHMENT TYPE DROPDOWN
                case "select": {
                    const select = document.createElement("select");

                    select.className =
                        "form-control attachment-input attachment-type-select";

                    const placeholder = document.createElement("option");
                    placeholder.value = "";
                    placeholder.textContent = "-- Select --";

                    select.appendChild(placeholder);

                    (header.options || []).forEach(optionValue => {
                        const option = document.createElement("option");

                        option.value = optionValue;
                        option.textContent = optionValue;

                        select.appendChild(option);
                    });

                    select.value = value || "";

                    select.addEventListener("change", () => {
                        sync();
                        clearError();
                    });

                    td.appendChild(select);
                    td._input = select;
                    break;
                }

                // TEXT INPUT
                case "text": {
                    const input = document.createElement("input");

                    input.type = "text";
                    input.className =
                        "form-control attachment-input";

                    input.value = value || "";

                    input.addEventListener("input", () => {
                        sync();
                        clearError();
                    });

                    td.appendChild(input);
                    td._input = input;
                    break;
                }

                // DATE INPUT
                case "date": {
                    const input = document.createElement("input");

                    input.type = "date";
                    input.className =
                        "form-control attachment-input";

                    input.value = value || "";

                    input.addEventListener("change", () => {
                        sync();
                        clearError();
                    });

                    td.appendChild(input);
                    td._input = input;
                    break;
                }

                // CHECKBOX
                case "checkbox": {
                    const wrapper = document.createElement("div");

                    wrapper.className =
                        "attachment-checkbox-cell";

                    const input = document.createElement("input");

                    input.type = "checkbox";
                    input.className =
                        "attachment-track-checkbox";

                    input.checked = Boolean(value);

                    input.addEventListener("change", () => {
                        const row = input.closest(
                            "tr[data-attachment-row]"
                        );

                        updateExpiryRequired(row);
                        sync();
                        clearError();
                    });

                    wrapper.appendChild(input);
                    td.appendChild(wrapper);
                    td._input = input;
                    break;
                }

                // FILE UPLOAD
                case "file": {
                    const wrapper = document.createElement("div");

                    wrapper.className = "attachment-file-wrapper";

                    const input = document.createElement("input");

                    input.type = "file";
                    input.className = "attachment-file-input";

                    // Apply the file picker restrictions from JSON.
                    // When restrictions are disabled, allow all file types.
                    if (config.fileRestrictions?.enabled) {
                        const allowedExtensions = (
                            config.fileRestrictions.fileTypes || []
                        )
                            .flatMap(type => type.extensions || [])
                            .map(extension => {
                                const normalized = String(extension).trim();

                                return normalized.startsWith(".")
                                    ? normalized
                                    : "." + normalized;
                            })
                            .filter(extension => extension !== ".");

                        if (allowedExtensions.length > 0) {
                            input.accept = allowedExtensions.join(",");
                        } else {
                            input.removeAttribute("accept");
                        }
                    } else {
                        input.removeAttribute("accept");
                    }

                    const removeFileButton =
                        document.createElement("button");

                    removeFileButton.type = "button";
                    removeFileButton.className =
                        "attachment-file-remove-button";

                    removeFileButton.title =
                        "Remove selected attachment";

                    removeFileButton.innerHTML =
                        '<i class="fas fa-trash"></i>';

                    removeFileButton.hidden = !value;

                    // REMOVE SELECTED FILE
                    removeFileButton.addEventListener("click", () => {
                        input.value = "";
                        removeFileButton.hidden = true;

                        const row = input.closest(
                            "tr[data-attachment-row]"
                        );

                        if (row) {
                            row._existingFileName = "";
                            row._existingUrl = "";
                        }

                        sync();
                        clearError();
                        clearModalError();
                    });

                    // FILE SELECTION
                    input.addEventListener("change", () => {
                        const file = input.files?.[0];

                        if (!file) {
                            removeFileButton.hidden =
                                !rowExistingFileName(input);

                            sync();
                            return;
                        }

                        const result = getFileRules(file);

                        // INVALID FILE
                        if (!result.allowed) {
                            input.value = "";

                            removeFileButton.hidden =
                                !rowExistingFileName(input);

                            sync();
                            showModalError(result.message);
                            return;
                        }

                        // VALID FILE
                        const row = input.closest(
                            "tr[data-attachment-row]"
                        );

                        if (row) {
                            row._existingFileName = "";
                            row._existingUrl = "";
                        }

                        removeFileButton.hidden = false;

                        clearError();
                        clearModalError();
                        sync();
                    });

                    wrapper.append(
                        input,
                        removeFileButton
                    );

                    td.appendChild(wrapper);
                    td._input = input;
                    td._removeFileButton = removeFileButton;
                    break;
                }

                default: {
                    td.textContent = value ?? "";
                    break;
                }
            }

            return td;
        }

        // --------------------------------------------------
        // READ ROW DATA
        // --------------------------------------------------

        function getRowRecord(row) {
            const record = {};

            config.headers.forEach((header, index) => {
                const cell = row.children[index];
                const input = cell?._input;

                if (!input) {
                    record[header.field] = "";
                    return;
                }

                if (header.type === "checkbox") {
                    record[header.field] = input.checked;
                } else if (header.type === "file") {
                    const file = input.files?.[0];

                    record[header.field] =
                        file?.name ||
                        row._existingFileName ||
                        "";

                    if (row._existingUrl) {
                        record.fileUrl = row._existingUrl;
                    }
                } else if (header.type !== "show") {
                    record[header.field] = input.value;
                }
            });

            return record;
        }

        // --------------------------------------------------
        // EXPIRY DATE REQUIRED VALIDATION
        // --------------------------------------------------

        function updateExpiryRequired(row) {
            if (!row) return;

            const expiryHeader = getHeader("expiryDate");

            if (!expiryHeader?.requiredWhen) return;

            const dependencyHeader = getHeader(
                expiryHeader.requiredWhen.field
            );

            if (!dependencyHeader) return;

            const dependencyIndex =
                config.headers.indexOf(dependencyHeader);

            const expiryIndex =
                config.headers.indexOf(expiryHeader);

            const dependencyInput =
                row.children[dependencyIndex]?._input;

            const expiryInput =
                row.children[expiryIndex]?._input;

            if (!dependencyInput || !expiryInput) return;

            const isRequired =
                dependencyInput.checked ===
                expiryHeader.requiredWhen.value;

            expiryInput.required = Boolean(isRequired);

            expiryInput.classList.toggle(
                "attachment-required",
                Boolean(isRequired)
            );
        }

        // --------------------------------------------------
        // SYNC GRID DATA AND FILE INPUTS
        // --------------------------------------------------

        function sync() {
            if (!config) return;

            const records = [];

            const fileFieldName =
                container.dataset.filesFieldName ||
                "AttachmentFiles";

            let fileIndex = 0;

            body.querySelectorAll(
                "tr[data-attachment-row]"
            ).forEach(row => {
                const record = getRowRecord(row);

                const fileHeaderIndex = config.headers.findIndex(
                    header => header.type === "file"
                );

                if (fileHeaderIndex !== -1) {
                    const fileInput =
                        row.children[fileHeaderIndex]?._input;

                    if (fileInput) {
                        const selectedFile =
                            fileInput.files?.[0];

                        if (selectedFile) {
                            fileInput.name =
                                `${fileFieldName}[${fileIndex}]`;

                            fileIndex++;
                        } else {
                            fileInput.removeAttribute("name");
                        }
                    }
                }

                records.push(record);
            });

            hidden.value = JSON.stringify(records);
        }

        // --------------------------------------------------
        // ADD ATTACHMENT ROW
        // --------------------------------------------------

        function addRow(record = {}) {
            const row = document.createElement("tr");

            row.dataset.attachmentRow = "true";

            row._existingFileName = record.fileName || "";
            row._existingUrl = record.fileUrl || "";

            config.headers.forEach(header => {
                const cell = createCell(header, record);
                row.appendChild(cell);
            });

            // ACTION COLUMN
            const actionCell = document.createElement("td");

            actionCell.className =
                "attachment-action-cell text-center";

            const deleteButton =
                document.createElement("button");

            deleteButton.type = "button";
            deleteButton.className =
                "attachment-delete-button";

            deleteButton.title = "Delete attachment";

            deleteButton.innerHTML =
                '<i class="fas fa-trash"></i>';

            deleteButton.addEventListener("click", () => {
                row.remove();
                sync();
                clearError();
            });

            actionCell.appendChild(deleteButton);
            row.appendChild(actionCell);

            body.appendChild(row);

            updateExpiryRequired(row);
            sync();
        }

        // --------------------------------------------------
        // VALIDATE ROWS
        // --------------------------------------------------

        function validateRows() {
            const allRows = Array.from(
                body.querySelectorAll(
                    "tr[data-attachment-row]"
                )
            );

            for (
                let rowIndex = 0;
                rowIndex < allRows.length;
                rowIndex++
            ) {
                const row = allRows[rowIndex];

                for (
                    let index = 0;
                    index < config.headers.length;
                    index++
                ) {
                    const header = config.headers[index];
                    const input = row.children[index]?._input;

                    if (!input) continue;

                    if (header.requiredWhen) {
                        const dependencyHeader = getHeader(
                            header.requiredWhen.field
                        );

                        if (!dependencyHeader) continue;

                        const dependencyIndex =
                            config.headers.indexOf(dependencyHeader);

                        const dependencyInput =
                            row.children[dependencyIndex]?._input;

                        const required =
                            dependencyInput &&
                            dependencyInput.checked ===
                            header.requiredWhen.value;

                        input.required = Boolean(required);

                        input.classList.toggle(
                            "attachment-required",
                            Boolean(required)
                        );

                        if (
                            required &&
                            !String(input.value || "").trim()
                        ) {
                            input.focus();

                            return (
                                `Row ${rowIndex + 1}: ` +
                                `${header.title} is required.`
                            );
                        }
                    }
                }
            }

            return "";
        }

        // --------------------------------------------------
        // MODAL CONTROLS
        // --------------------------------------------------

        function openModal() {
            if (!modal) return;

            if (
                window.bootstrap &&
                window.bootstrap.Modal
            ) {
                window.bootstrap.Modal
                    .getOrCreateInstance(modal)
                    .show();
            } else if (
                window.jQuery &&
                typeof jQuery.fn.modal === "function"
            ) {
                jQuery(modal).modal("show");
            }
        }

        function closeModal() {
            if (!modal) return;

            if (
                window.bootstrap &&
                window.bootstrap.Modal
            ) {
                window.bootstrap.Modal
                    .getOrCreateInstance(modal)
                    .hide();
            } else if (
                window.jQuery &&
                typeof jQuery.fn.modal === "function"
            ) {
                jQuery(modal).modal("hide");
            }
        }

        // Clear modal error when the modal closes.
        if (modal) {
            if (window.jQuery) {
                jQuery(modal).on("hidden.bs.modal", () => {
                    clearModalError();
                });
            } else {
                modal.addEventListener("hidden.bs.modal", () => {
                    clearModalError();
                });
            }
        }

        // --------------------------------------------------
        // BUTTON EVENTS
        // --------------------------------------------------

        container.addEventListener("click", event => {
            const action = event.target.closest(
                "[data-attachment-action]"
            );

            if (!action || !container.contains(action)) return;

            switch (action.dataset.attachmentAction) {
                case "add":
                    addRow();
                    break;

                case "show-limits":
                    clearModalError();
                    openModal();
                    break;

                case "close-limits":
                    closeModal();
                    break;
            }
        });

        container.addEventListener("keydown", event => {
            if (
                event.key === "Escape" &&
                modal?.classList.contains("show")
            ) {
                closeModal();
            }
        });

        // --------------------------------------------------
        // LOAD CONFIGURATION
        // --------------------------------------------------

        try {
            if (!head || !body || !hidden || !modal) {
                throw new Error(
                    "Attachment component HTML is incomplete."
                );
            }

            const response = await fetch(
                container.dataset.configUrl,
                { cache: "no-store" }
            );

            if (!response.ok) {
                throw new Error(
                    "Unable to load attachment configuration."
                );
            }

            config = await response.json();

            if (
                !Array.isArray(config.headers) ||
                config.headers.length === 0
            ) {
                throw new Error(
                    "Attachment configuration has no headers."
                );
            }

            // BUILD TABLE HEADERS
            head.innerHTML = "";
            body.innerHTML = "";

            const headerRow = document.createElement("tr");

            config.headers.forEach(header => {
                const th = document.createElement("th");

                th.textContent = header.title;
                headerRow.appendChild(th);
            });

            const actionHeader = document.createElement("th");

            actionHeader.textContent = "Action";
            headerRow.appendChild(actionHeader);

            head.appendChild(headerRow);

            // BUILD FILE RESTRICTIONS
            renderFileRestrictions();

            // LOAD EXISTING JSON DATA
            let initialRecords = [];

            if (hidden.value) {
                try {
                    initialRecords = JSON.parse(hidden.value);
                } catch {
                    initialRecords = [];
                }
            }

            if (
                Array.isArray(initialRecords) &&
                initialRecords.length > 0
            ) {
                initialRecords.forEach(record => addRow(record));
            } else {
                addRow();
            }

        } catch (error) {
            console.error(
                "Attachment grid initialisation failed:",
                error
            );

            if (head) head.innerHTML = "";
            if (body) body.innerHTML = "";

            if (body) {
                const row = document.createElement("tr");
                const cell = document.createElement("td");

                cell.colSpan = config?.headers?.length
                    ? config.headers.length + 1
                    : 1;

                cell.className =
                    "text-danger text-center";

                cell.textContent = error.message;

                row.appendChild(cell);
                body.appendChild(row);
            }

            showError(error.message);
        }

        // --------------------------------------------------
        // PUBLIC COMPONENT METHODS
        // --------------------------------------------------

        container.attachmentValidate = function () {
            if (!config) {
                showError(
                    "Attachment configuration has not loaded."
                );

                return false;
            }

            clearError();

            const message = validateRows();

            if (message) {
                showError(message);
                return false;
            }

            sync();
            return true;
        };

        container.attachmentSync = sync;

        container.attachmentSetRows = function (records) {
            if (!config) return false;

            body.innerHTML = "";

            if (Array.isArray(records) && records.length > 0) {
                records.forEach(record => addRow(record));
            } else {
                addRow();
            }

            sync();
            return true;
        };
    }

    // --------------------------------------------------
    // INITIALISE ALL ATTACHMENT GRIDS
    // --------------------------------------------------

    function initialiseAll() {
        document.querySelectorAll(
            COMPONENT_SELECTOR
        ).forEach(container => {
            initialiseAttachmentGrid(container);
        });
    }

    if (document.readyState === "loading") {
        document.addEventListener(
            "DOMContentLoaded",
            initialiseAll
        );
    } else {
        initialiseAll();
    }

    // --------------------------------------------------
    // GLOBAL API
    // --------------------------------------------------

    window.CommonAttachmentGrid = {
        validateAll: function () {
            let isValid = true;

            attachmentGrids.forEach(container => {
                if (
                    typeof container.attachmentValidate !==
                    "function"
                ) {
                    isValid = false;
                    return;
                }

                if (!container.attachmentValidate()) {
                    isValid = false;
                }
            });

            return isValid;
        },

        syncAll: function () {
            attachmentGrids.forEach(container => {
                if (
                    typeof container.attachmentSync ===
                    "function"
                ) {
                    container.attachmentSync();
                }
            });
        },

        setRows: function (gridId, records) {
            const container = document.getElementById(gridId);

            if (
                !container ||
                typeof container.attachmentSetRows !== "function"
            ) {
                return false;
            }

            return container.attachmentSetRows(records);
        }
    };

})();