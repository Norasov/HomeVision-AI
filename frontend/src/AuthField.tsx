import { useState } from "react";
import { Check, AlertCircle } from "lucide-react";
import "./auth-feedback.css";

type FieldName = "fullName" | "email" | "password";
const labels = {
  fullName: "Имя и фамилия",
  email: "Электронная почта",
  password: "Пароль",
};

export function AuthField({
  name,
  register,
}: {
  name: FieldName;
  register: boolean;
}) {
  const [showError, setShowError] = useState(false);
  const [valid, setValid] = useState(false);
  const [progress, setProgress] = useState(0);
  const [missing, setMissing] = useState(
    "От 8 до 100 символов, минимум одна буква и одна цифра.",
  );
  const newPassword = name === "password" && register;
  const invalid = showError && !valid;
  const id = "feedback-" + name;

  function update(input: HTMLInputElement) {
    const v = input.value;
    if (newPassword) {
      const needs = [
        v.length < 8 && "увеличьте длину до 8 символов",
        !/\p{L}/u.test(v) && "добавьте букву",
        !/[0-9]/.test(v) && "добавьте цифру",
      ].filter(Boolean);
      const message = needs.join(", ");
      const hint = message
        ? message.charAt(0).toUpperCase() + message.slice(1) + "."
        : "";
      input.setCustomValidity(hint);
      setMissing(hint);
      setProgress(v ? Math.max(0.12, (3 - needs.length) / 3) : 0);
    } else if (name === "email") {
      setProgress(
        !v ? 0 : !v.includes("@") ? 0.24 : v.endsWith("@") ? 0.45 : 0.7,
      );
    }
    setValid(input.validity.valid);
  }
  const error =
    name === "email"
      ? "Введите адрес в формате name@example.com."
      : name === "fullName"
        ? "Укажите имя и фамилию."
        : "Введите пароль.";
  return (
    <div className="authField">
      <label>
        {labels[name]}
        <span className="feedbackBox">
          <input
            name={name}
            type={name === "fullName" ? "text" : name}
            autoComplete={
              name === "fullName"
                ? "name"
                : name === "email"
                  ? "email"
                  : register
                    ? "new-password"
                    : "current-password"
            }
            required
            maxLength={name === "email" ? 254 : 100}
            pattern={name === "email" ? undefined : String.raw`.*\S.*`}
            aria-invalid={invalid}
            aria-describedby={id}
            onChange={(e) => update(e.currentTarget)}
            onFocus={() => setShowError(false)}
            onBlur={(e) => {
              update(e.currentTarget);
              setShowError(true);
            }}
          />
          {valid ? (
            <Check className="feedbackCheck" aria-hidden="true" />
          ) : invalid ? (
            <AlertCircle className="feedbackError" aria-hidden="true" />
          ) : (
            progress > 0 && (
              <svg
                className="feedbackProgress"
                viewBox="0 0 24 24"
                aria-hidden="true"
              >
                <circle
                  cx="12"
                  cy="12"
                  r="9"
                  pathLength="1"
                  strokeDasharray="1"
                  strokeDashoffset={1 - progress}
                />
              </svg>
            )
          )}
        </span>
      </label>
      <div id={id} className="fieldHint" aria-live="polite">
        {newPassword
          ? valid
            ? "Пароль соответствует требованиям."
            : missing
          : invalid
            ? error
            : ""}
      </div>
    </div>
  );
}
