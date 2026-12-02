document.addEventListener('DOMContentLoaded', function () {
    const modalEl = document.getElementById('manageCourseModal');
    if (!modalEl) return;

    const courseSelect = document.getElementById('modalCourseId');
    const instructorSelect = document.getElementById('modalInstructorId');
    const instructorMultiSelect = document.getElementById('modalInstructorIds');
    const instructorMultiDropdownBtn = document.getElementById('modalInstructorIdsDropdownBtn');
    const instructorMultiDropdownMenu = document.getElementById('modalInstructorIdsDropdownMenu');
    const fullDayCheckbox = document.getElementById('modalIsFullDay');
    const totalHoursInput = document.getElementById('modalContactHours');
    const targetHoursDisplay = document.getElementById('targetHoursDisplay');
    const errorDiv = document.getElementById('manageCourseErrors');

    const sectionDetailsBaseUrl = modalEl.dataset.sectionDetailsUrl || '';
    const getSectionDetailsUrl = (sectionId) => `${sectionDetailsBaseUrl}?sectionId=${sectionId}`;
    const getCourseDetailsUrl = modalEl.dataset.courseDetailsUrl || '';
    const saveCourseSectionUrl = modalEl.dataset.saveSectionUrl || '';
    const semester = modalEl.dataset.semester || '';
    const academicYear = modalEl.dataset.academicYear || '';
    const offeringId = parseInt(modalEl.dataset.offeringId || '0', 10);
    const isArchitecture = (modalEl.dataset.department || '').trim().toLowerCase() === 'architecture';

    const btnAddRT = document.getElementById('btnAddRoomType');
    const selectAddRT = document.getElementById('roomTypeAdderSelect');
    const containerRT = document.getElementById('roomRequirementsContainer');
    const emptyMsg = document.getElementById('emptyRoomMsg');
    const sumDisplay = document.getElementById('hoursSumDisplay');

    const roomTypeMap = {};
    if (selectAddRT) {
        Array.from(selectAddRT.options).forEach(opt => {
            if (opt.value) roomTypeMap[opt.value] = opt.textContent.trim();
        });
    }

    modalEl.addEventListener('show.bs.modal', function (event) {
        const button = event.relatedTarget;
        const batchId = button.getAttribute('data-batch-id');
        const sectionId = button.getAttribute('data-section-id');
        const courseId = button.getAttribute('data-course-id');

        document.getElementById('modalBatchId').value = batchId || '';
        document.getElementById('sectionId').value = sectionId || '';
        errorDiv.classList.add('d-none');
        errorDiv.textContent = '';

        containerRT.innerHTML = '';
        if (emptyMsg) emptyMsg.style.display = 'block';
        courseSelect.value = '';
        instructorSelect.innerHTML = '<option value="">-- Select Course First --</option>';
        if (instructorMultiSelect) instructorMultiSelect.innerHTML = '';
        totalHoursInput.value = '';
        targetHoursDisplay.innerText = '0';
        updateSum();

        if (sectionId && courseId) {
            courseSelect.value = courseId;
            fetchCourseDetails(courseId).then(() => {
                fetch(getSectionDetailsUrl(sectionId))
                    .then(r => r.json())
                    .then(sectionData => {
                        if (isArchitecture && instructorMultiSelect && Array.isArray(sectionData.instructorIds)) {
                            const selected = new Set(sectionData.instructorIds.map(String));
                            Array.from(instructorMultiSelect.options).forEach(opt => {
                                opt.selected = selected.has(String(opt.value));
                            });
                            rebuildInstructorMultiDropdown();
                        } else if (sectionData.instructorId) {
                            instructorSelect.value = sectionData.instructorId;
                        }

                        if (fullDayCheckbox) fullDayCheckbox.checked = !!sectionData.isFullDay;

                        if (sectionData.roomRequirements && sectionData.roomRequirements.length > 0) {
                            if (emptyMsg) emptyMsg.style.display = 'none';
                            sectionData.roomRequirements.forEach(req => {
                                addRoomTypeRow(req.roomTypeId, req.roomTypeName, req.hoursPerWeek);
                            });
                            updateSum();
                        }
                    })
                    .catch(err => console.error('Error loading section details:', err));
            });
        }
    });

    function updateInstructorMultiDropdownButton() {
        if (!isArchitecture || !instructorMultiDropdownBtn || !instructorMultiSelect) return;
        const selected = Array.from(instructorMultiSelect.selectedOptions).map(o => o.textContent.trim());
        instructorMultiDropdownBtn.textContent = selected.length === 0 ? 'Select instructors' :
            selected.length <= 2 ? selected.join(', ') :
                `${selected.length} instructors selected`;
    }

    function rebuildInstructorMultiDropdown() {
        if (!isArchitecture || !instructorMultiDropdownMenu) return;
        instructorMultiDropdownMenu.innerHTML = '';
        const opts = Array.from(instructorMultiSelect.options);
        if (opts.length === 0) {
            instructorMultiDropdownMenu.innerHTML = '<li><span class="dropdown-item-text text-muted small">Select course first</span></li>';
        } else {
            opts.forEach(opt => {
                const li = document.createElement('li');
                li.innerHTML = `
                    <div class="dropdown-item py-1">
                        <div class="form-check">
                            <input class="form-check-input" type="checkbox" data-value="${opt.value}" ${opt.selected ? 'checked' : ''} ${opt.disabled ? 'disabled' : ''}>
                            <label class="form-check-label w-100">${opt.textContent}</label>
                        </div>
                    </div>`;
                instructorMultiDropdownMenu.appendChild(li);
            });
        }
        updateInstructorMultiDropdownButton();
    }

    if (isArchitecture && instructorMultiDropdownMenu) {
        instructorMultiDropdownMenu.addEventListener('change', function (e) {
            if (e.target.type === 'checkbox') {
                const val = e.target.dataset.value;
                const opt = Array.from(instructorMultiSelect.options).find(o => o.value === val);
                if (opt) opt.selected = e.target.checked;
                updateInstructorMultiDropdownButton();
            }
        });
    }

    function fetchCourseDetails(courseId) {
        instructorSelect.innerHTML = '<option value="">Loading instructors...</option>';
        if (instructorMultiSelect) instructorMultiSelect.innerHTML = '';

        return fetch(`${getCourseDetailsUrl}?courseId=${courseId}&semester=${encodeURIComponent(semester)}&academicYear=${encodeURIComponent(academicYear)}`)
            .then(r => r.json())
            .then(data => {
                totalHoursInput.value = data.contactHours;
                targetHoursDisplay.innerText = data.contactHours;
                instructorSelect.innerHTML = '<option value="">-- Unassigned --</option>';

                (data.qualifiedInstructors || []).forEach(instr => {
                    const label = `${instr.name} (${instr.currentLoad}/${instr.maxLoad} hrs)`;
                    const opt = new Option(label, instr.id);
                    if (instr.isOverloaded) {
                        opt.disabled = true;
                        opt.text += ' (Overloaded)';
                    }
                    instructorSelect.add(opt.cloneNode(true));
                    if (instructorMultiSelect) instructorMultiSelect.add(opt);
                });

                if (isArchitecture) rebuildInstructorMultiDropdown();
                updateSum();
            })
            .catch(() => {
                instructorSelect.innerHTML = '<option value="">Error loading</option>';
            });
    }

    courseSelect.addEventListener('change', function () {
        containerRT.innerHTML = '';
        if (emptyMsg) emptyMsg.style.display = 'block';
        fetchCourseDetails(this.value);
    });

    btnAddRT.addEventListener('click', function () {
        const rtId = selectAddRT.value;
        if (!rtId) return;
        if (containerRT.querySelector(`[data-rt-id="${rtId}"]`)) {
            selectAddRT.classList.add('is-invalid');
            setTimeout(() => selectAddRT.classList.remove('is-invalid'), 1000);
            return;
        }
        if (emptyMsg) emptyMsg.style.display = 'none';
        addRoomTypeRow(rtId, roomTypeMap[rtId], '');
        updateSum();
    });

    function addRoomTypeRow(rtId, rtName, hours) {
        const rowHtml = `
            <div class="input-group mb-2 room-req-row border rounded shadow-sm overflow-hidden" data-rt-id="${rtId}">
                <span class="input-group-text border-0 bg-white fw-medium" style="width: 50%">${rtName}</span>
                <input type="number" class="form-control border-0 rt-hours-input" min="1" placeholder="Hrs" value="${hours}" required />
                <button type="button" class="btn btn-outline-danger border-0 remove-rt-btn"><i class="bi bi-x-lg"></i></button>
            </div>`;
        containerRT.insertAdjacentHTML('beforeend', rowHtml);
    }

    containerRT.addEventListener('click', e => {
        if (e.target.closest('.remove-rt-btn')) {
            e.target.closest('.room-req-row').remove();
            if (!containerRT.querySelector('.room-req-row')) emptyMsg.style.display = 'block';
            updateSum();
        }
    });

    containerRT.addEventListener('input', e => {
        if (e.target.classList.contains('rt-hours-input')) updateSum();
    });

    function updateSum() {
        let sum = 0;
        document.querySelectorAll('.rt-hours-input').forEach(i => sum += parseInt(i.value || 0));
        sumDisplay.innerText = sum;
        const total = parseInt(totalHoursInput.value || 0);
        sumDisplay.className = (total > 0 && sum !== total) ? 'text-danger fw-bold' : 'text-success fw-bold';
    }

    document.getElementById('saveCourseBtn').addEventListener('click', function () {
        const form = document.getElementById('manageCourseForm');
        if (!form.checkValidity()) {
            form.classList.add('was-validated');
            return;
        }

        const roomRequirements = [];
        let currentSum = 0;
        document.querySelectorAll('.room-req-row').forEach(row => {
            const hrs = parseInt(row.querySelector('.rt-hours-input').value);
            roomRequirements.push({ roomTypeId: parseInt(row.dataset.rtId), hours: hrs });
            currentSum += hrs;
        });

        const totalHours = parseInt(totalHoursInput.value || 0);
        if (currentSum !== totalHours) {
            errorDiv.textContent = `Hour breakdown (${currentSum}) does not match total hours (${totalHours}).`;
            errorDiv.classList.remove('d-none');
            return;
        }

        const btn = this;
        btn.disabled = true;
        const payload = {
            sectionId: parseInt(document.getElementById('sectionId').value || '0'),
            offeringId: offeringId,
            batchId: parseInt(document.getElementById('modalBatchId').value),
            courseId: parseInt(courseSelect.value),
            instructorId: instructorSelect.value || null,
            instructorIds: isArchitecture ? Array.from(instructorMultiSelect.selectedOptions).map(o => o.value) : [],
            totalHours: totalHours,
            isFullDay: fullDayCheckbox ? fullDayCheckbox.checked : false,
            roomRequirements: roomRequirements
        };

        fetch(saveCourseSectionUrl, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(payload)
        })
        .then(r => r.json().then(data => r.ok ? data : Promise.reject(data)))
        .then(() => location.reload())
        .catch(err => {
            errorDiv.textContent = err.error || 'Failed to save.';
            errorDiv.classList.remove('d-none');
            btn.disabled = false;
        });
    });
});
