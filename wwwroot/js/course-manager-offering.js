(function () {
    function getMeta() {
        const el = document.getElementById('addCourseModal');
        return {
            year: el ? (el.dataset.academicYear || '') : '',
            semester: el ? (el.dataset.semester || '') : ''
        };
    }

    window.openAddCourseModal = function (sectionId) {
        document.getElementById('targetSectionId').value = sectionId;
        new bootstrap.Modal(document.getElementById('addCourseModal')).show();
    };

    window.submitAddCourse = function () {
        const meta = getMeta();
        const sectionId = document.getElementById('targetSectionId').value;
        const courseId = document.getElementById('courseSelect').value;

        $.post('/CourseManager/AddCourseToSection', { sectionId, courseId, year: meta.year, semester: meta.semester })
            .done(() => location.reload())
            .fail(err => {
                console.error('Error adding course:', err);
                alert('Failed to add course. See console for details.');
            });
    };

    window.openAssignInstructorModal = async function (assignmentId, courseName, hours, courseId) {
        const meta = getMeta();
        document.getElementById('targetAssignmentId').value = assignmentId;
        document.getElementById('targetCourseId').value = courseId;
        document.getElementById('assignModalTitle').innerText = `Assigning for: ${courseName} (${hours} Contact Hours)`;
        document.getElementById('assignErrorMessage').style.display = 'none';

        const instructorListDiv = document.getElementById('instructorList');
        instructorListDiv.innerHTML = '<div class="text-center p-3 text-secondary">Loading qualified instructors...</div>';

        const modal = new bootstrap.Modal(document.getElementById('assignInstructorModal'));
        modal.show();

        try {
            const response = await fetch(`/CourseManager/GetInstructorsForCourse?courseId=${courseId}&year=${encodeURIComponent(meta.year)}&semester=${encodeURIComponent(meta.semester)}`);
            const instructors = await response.json();

            if (!instructors || instructors.length === 0) {
                instructorListDiv.innerHTML = '<div class="alert alert-info">No qualified instructors found for this course.</div>';
                return;
            }

            let html = '';
            instructors.forEach(instructor => {
                const isOverloaded = instructor.isOverloaded;
                const buttonClass = isOverloaded ? 'btn-outline-secondary disabled' : 'btn-primary';
                const buttonText = isOverloaded ? 'Overloaded' : 'Assign';
                const projectedTextClass = isOverloaded ? 'text-danger fw-bold' : 'text-success';

                html += `
                    <div class="list-group-item d-flex justify-content-between align-items-center">
                        <div>
                            <h6 class="mb-1">${instructor.name} <span class="badge bg-secondary ms-2">${instructor.dept}</span></h6>
                            <small class="text-muted">
                                Current Load: ${instructor.load} hrs. Projected Load: <span class="${projectedTextClass}">${instructor.projectedLoad}</span> / ${instructor.limit} hrs
                            </small>
                        </div>
                        <button class="btn btn-sm ${buttonClass}"
                                ${isOverloaded ? 'disabled' : ''}
                                onclick="submitAssignInstructor('${assignmentId}', '${instructor.id}', '${courseName}')">
                            ${buttonText}
                        </button>
                    </div>
                `;
            });
            instructorListDiv.innerHTML = html;
        } catch (error) {
            instructorListDiv.innerHTML = '<div class="alert alert-danger">Error fetching instructor data. Check console.</div>';
            console.error('AJAX Error:', error);
        }
    };

    window.submitAssignInstructor = function (assignmentId, instructorId, courseName) {
        document.getElementById('assignErrorMessage').style.display = 'none';

        $.post('/CourseManager/AssignInstructor', { assignmentId, instructorId })
            .done(() => {
                new bootstrap.Modal(document.getElementById('assignInstructorModal')).hide();
                location.reload();
            })
            .fail(xhr => {
                const errorMessageDiv = document.getElementById('assignErrorMessage');
                errorMessageDiv.innerText = xhr.responseText || `Failed to assign ${courseName}.`;
                errorMessageDiv.style.display = 'block';
            });
    };
})();
