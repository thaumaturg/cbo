import { LIMITS } from "@/domain/limits.js";
import { computed, ref } from "vue";

const DEFAULT_QUESTION_COUNT = 5;
const DEFAULT_COST_STEP = 10;

const defaultCost = (questionNumber) => Math.min(questionNumber * DEFAULT_COST_STEP, LIMITS.topics.questionCostMax);

const createEmptyQuestion = (questionNumber) => ({
  id: null,
  questionNumber,
  cost: defaultCost(questionNumber),
  text: "",
  answer: "",
  comment: "",
});

const createEmptyQuestions = () =>
  Array.from({ length: DEFAULT_QUESTION_COUNT }, (_, index) => createEmptyQuestion(index + 1));

const validateCostField = (value, fieldName) => {
  const { questionCostMin, questionCostMax } = LIMITS.topics;
  if (value === null || value === undefined || value === "") {
    return `${fieldName} is required.`;
  }
  if (value < questionCostMin) {
    return `${fieldName} must be at least ${questionCostMin}.`;
  }
  if (value > questionCostMax) {
    return `${fieldName} must be at most ${questionCostMax}.`;
  }
  return null;
};

// The server trims text before checking its length, so count the trimmed text too
const lengthError = (fieldName, value, max) => {
  const length = value?.trim().length ?? 0;
  return length > max ? `${fieldName} can be at most ${max} characters (currently ${length}).` : null;
};

const validateQuestion = (question) => {
  const { questionTextLengthMax, answerLengthMax, commentLengthMax } = LIMITS.topics;
  const errors = {
    text: question.text?.trim()
      ? lengthError("Question", question.text, questionTextLengthMax)
      : "Question is required.",
    answer: question.answer?.trim() ? lengthError("Answer", question.answer, answerLengthMax) : "Answer is required.",
    comment: lengthError("Comment", question.comment, commentLengthMax),
    cost: validateCostField(question.cost, "Cost"),
  };

  return Object.fromEntries(Object.entries(errors).filter(([, message]) => message));
};

const SERVER_QUESTION_FIELD = /^questions\[(\d+)\]\.(cost|text|answer|comment)$/;

// Server errors for the table's cells, in the shape validateAllQuestions produces
const toQuestionErrors = (errors = {}) => {
  const byIndex = {};
  for (const [field, messages] of Object.entries(errors)) {
    const match = SERVER_QUESTION_FIELD.exec(field);
    if (!match) continue;
    const [, index, name] = match;
    byIndex[index] = { ...byIndex[index], [name]: messages.join(" ") };
  }
  return byIndex;
};

/**
 * The topic's questions table for `useTopicViewModel`: its rows, adding, removing and renumbering them, the
 * client-side checks of each cell and of the whole list, and the server's errors for the cells.
 */
export function useTopicQuestions() {
  const questions = ref(createEmptyQuestions());
  const questionErrors = ref({});

  const canAddQuestion = computed(() => questions.value.length < LIMITS.topics.questionsMax);
  const canRemoveQuestion = computed(() => questions.value.length > LIMITS.topics.questionsMin);

  const renumberQuestions = () => {
    questions.value.forEach((question, index) => {
      question.questionNumber = index + 1;
    });
  };

  const addQuestion = () => {
    if (!canAddQuestion.value) return;
    questions.value.push(createEmptyQuestion(questions.value.length + 1));
    questionErrors.value = {};
  };

  const removeQuestion = (index) => {
    if (!canRemoveQuestion.value) return;
    questions.value.splice(index, 1);
    renumberQuestions();
    questionErrors.value = {};
  };

  const totalCost = computed(() => questions.value.reduce((sum, q) => sum + (Number(q.cost) || 0), 0));

  const totalCostError = computed(() =>
    totalCost.value > LIMITS.topics.questionsCostTotalMax
      ? `The total cost of the questions cannot be more than ${LIMITS.topics.questionsCostTotalMax} (currently ${totalCost.value}).`
      : null,
  );

  const questionCountError = computed(() =>
    questions.value.length > LIMITS.topics.questionsMax
      ? `A topic can have at most ${LIMITS.topics.questionsMax} questions (currently ${questions.value.length}).`
      : null,
  );

  const validateAllQuestions = () => {
    const allErrors = {};
    let hasAnyError = !!totalCostError.value || !!questionCountError.value;

    questions.value.forEach((q, index) => {
      const errors = validateQuestion(q, index);
      if (Object.keys(errors).length > 0) {
        allErrors[index] = errors;
        hasAnyError = true;
      }
    });

    questionErrors.value = allErrors;
    return !hasAnyError;
  };

  const getFieldError = (index, field) => {
    return questionErrors.value[index]?.[field] || null;
  };

  // Question cells validate eagerly, like the VeeFields (see `eager()`): first when the user leaves
  // the cell, then on every change while the cell is invalid
  const validateCell = (index, field) => {
    const question = questions.value[index];
    if (!question) return;

    const message = validateQuestion(question)[field];
    const rowErrors = { ...questionErrors.value[index] };
    if (message) {
      rowErrors[field] = message;
    } else {
      delete rowErrors[field];
    }
    questionErrors.value = { ...questionErrors.value, [index]: rowErrors };
  };

  // Deferred because InputNumber emits `blur` before the value it commits on blur
  const onCellBlur = (index, field) => queueMicrotask(() => validateCell(index, field));

  const onCellUpdate = (index, field, value) => {
    questions.value[index][field] = value;
    if (hasFieldError(index, field)) validateCell(index, field);
  };

  const hasFieldError = (index, field) => {
    return !!getFieldError(index, field);
  };

  // Shows the saved questions, or the default ones when there are none, with no errors
  const resetQuestions = (savedQuestions) => {
    questions.value =
      savedQuestions?.length > 0
        ? savedQuestions.map((q) => ({
            id: q.id,
            questionNumber: q.questionNumber,
            cost: q.cost,
            text: q.text,
            answer: q.answer,
            comment: q.comment || "",
          }))
        : createEmptyQuestions();
    questionErrors.value = {};
  };

  const applyPastedQuestions = (pastedQuestions) => {
    // Keeps the ids of the rows the pasted questions land on
    questions.value = pastedQuestions.map((question, index) => ({
      ...question,
      id: questions.value[index]?.id || null,
      comment: question.comment ?? "",
    }));
    questionErrors.value = {};
  };

  // Returns the API fields whose messages it shows, so that the banner leaves them out
  const applyQuestionServerErrors = (errors) => {
    questionErrors.value = toQuestionErrors(errors);
    return Object.keys(errors ?? {}).filter((field) => SERVER_QUESTION_FIELD.test(field));
  };

  return {
    questions,
    canAddQuestion,
    canRemoveQuestion,
    addQuestion,
    removeQuestion,
    totalCost,
    totalCostError,
    questionCountError,
    validateAllQuestions,
    getFieldError,
    hasFieldError,
    onCellBlur,
    onCellUpdate,
    resetQuestions,
    applyPastedQuestions,
    applyQuestionServerErrors,
  };
}
