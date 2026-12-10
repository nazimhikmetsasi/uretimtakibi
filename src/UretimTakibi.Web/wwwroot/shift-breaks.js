for (const editor of document.querySelectorAll("[data-break-editor]")) {
    const rows = editor.querySelector("[data-break-rows]");
    const add = editor.querySelector("[data-break-add]");
    const template = rows.firstElementChild.cloneNode(true);
    add.hidden = false;

    function updateRows() {
        const current = Array.from(rows.children);
        current.forEach((row, index) => {
            for (const input of row.querySelectorAll("[data-break-field]")) {
                input.name = `Breaks[${index}].${input.dataset.breakField}`;
            }
            row.querySelector("[data-break-remove]").hidden = current.length === 1;
        });
    }

    add.addEventListener("click", () => {
        const row = template.cloneNode(true);
        for (const input of row.querySelectorAll("input")) {
            input.value = "";
        }
        rows.append(row);
        updateRows();
        row.querySelector("input").focus();
    });

    rows.addEventListener("click", (event) => {
        const remove = event.target.closest("[data-break-remove]");
        if (remove) {
            remove.closest("[data-break-row]").remove();
            updateRows();
            add.focus();
        }
    });
    updateRows();
}
